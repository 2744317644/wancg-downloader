using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Text.Json;

namespace WnacgDownloader.Core;

/// <summary>
/// Resolves hostnames through DNS-over-HTTPS and validates the returned IPs
/// with a real TLS handshake (SNI = original host), then connects directly.
/// This mirrors the iOS app's "DoH direct" mode.
/// </summary>
public sealed class DohResolver : IDisposable
{
    private const string DefaultEndpoint =
        "https://doh.pub/dns-query?name={host}&type=A";

    private static readonly string[] FallbackEndpoints =
    {
        "https://doh.pub/dns-query?name={host}&type=A",
        // IP-based endpoints work even when the DoH hostnames themselves are
        // blocked or slow to resolve.
        "https://223.5.5.5/resolve?name={host}&type=1",
        "https://120.53.53.53/dns-query?name={host}&type=A",
        "https://dns.alidns.com/resolve?name={host}&type=1",
        "https://cloudflare-dns.com/dns-query?name={host}&type=A",
    };

    private readonly string _endpointTemplate;
    private readonly HttpClient _http;
    private readonly Dictionary<string, CacheEntry> _cache = new();
    private readonly object _lock = new();

    private sealed record CacheEntry(DateTime Expires, List<IPAddress> Ips);

    public DohResolver(string? endpointTemplate)
    {
        _endpointTemplate = string.IsNullOrWhiteSpace(endpointTemplate)
            ? DefaultEndpoint
            : endpointTemplate.Trim();

        _http = new HttpClient(
            new SocketsHttpHandler
            {
                UseProxy = false,
                AllowAutoRedirect = true,
                ConnectTimeout = TimeSpan.FromSeconds(10),
            }
        )
        {
            Timeout = TimeSpan.FromSeconds(12),
        };
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/dns-json");
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(WnacgClient.UserAgent);
    }

    public async Task<IReadOnlyList<IPAddress>> ResolveAsync(
        string host,
        CancellationToken ct
    )
    {
        host = host.Trim().Trim('[', ']');
        if (IPAddress.TryParse(host, out var literal))
        {
            return new[] { literal };
        }

        lock (_lock)
        {
            if (_cache.TryGetValue(host, out var cached) && cached.Expires > DateTime.UtcNow)
            {
                return cached.Ips;
            }
        }

        var templates = new List<string>();
        if (_endpointTemplate.Contains("cloudflare-dns.com", StringComparison.OrdinalIgnoreCase))
        {
            // The old default Cloudflare DoH endpoint is unreachable on some
            // networks; try the domestic resolvers first in that case.
            templates.AddRange(FallbackEndpoints);
        }
        else
        {
            templates.Add(_endpointTemplate);
            templates.AddRange(FallbackEndpoints);
        }

        templates = templates.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        // Query all endpoints in parallel and validate each endpoint's IPs
        // concurrently. Use the first endpoint that yields a TLS-valid IP.
        // The system resolver runs in the same race as a last-resort source;
        // its IPs still have to pass TLS validation against the real host.
        var pending = templates
            .Select(template => ResolveViaEndpointAsync(template, host, ct))
            .ToList();
        pending.Add(ResolveViaSystemAsync(host, ct));

        while (pending.Count > 0)
        {
            var completed = await Task.WhenAny(pending);
            pending.Remove(completed);
            var valid = await completed;
            if (valid.Count > 0)
            {
                lock (_lock)
                {
                    _cache[host] = new CacheEntry(DateTime.UtcNow.AddMinutes(10), valid);
                }

                return valid;
            }
        }

        throw new IOException($"DoH 解析失败：{host}（没有可用的 IP，或返回的 IP 无法建立 TLS 连接）");
    }

    private async Task<List<IPAddress>> ResolveViaEndpointAsync(
        string template,
        string host,
        CancellationToken ct
    )
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            var candidates = await QueryAsync(template, host, timeout.Token);
            if (candidates.Count == 0)
            {
                return new List<IPAddress>();
            }

            return await ValidateAsync(host, candidates, timeout.Token);
        }
        catch
        {
            return new List<IPAddress>();
        }
    }

    private static async Task<List<IPAddress>> ResolveViaSystemAsync(
        string host,
        CancellationToken ct
    )
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(6));
            var ips = await Dns.GetHostAddressesAsync(host, timeout.Token);
            if (ips.Length == 0)
            {
                return new List<IPAddress>();
            }

            return await ValidateAsync(host, ips.ToList(), timeout.Token);
        }
        catch
        {
            return new List<IPAddress>();
        }
    }

    private async Task<List<IPAddress>> QueryAsync(
        string template,
        string host,
        CancellationToken ct
    )
    {
        var escaped = Uri.EscapeDataString(host);
        var url = template.Contains("{host}", StringComparison.Ordinal)
            ? template.Replace("{host}", escaped, StringComparison.Ordinal)
            : template + (template.Contains('?') ? "&" : "?") + "name=" + escaped + "&type=A";

        using var response = await _http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("Answer", out var answers) ||
            answers.ValueKind != JsonValueKind.Array)
        {
            return new List<IPAddress>();
        }

        var ips = new List<IPAddress>();
        var cnames = new List<string>();
        foreach (var answer in answers.EnumerateArray())
        {
            if (!answer.TryGetProperty("type", out var type) ||
                !answer.TryGetProperty("data", out var data) ||
                data.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var typeValue = type.ValueKind == JsonValueKind.Number
                ? type.GetInt32().ToString()
                : type.GetString();
            var value = data.GetString()?.Trim();
            if (string.IsNullOrEmpty(value))
            {
                continue;
            }

            if (typeValue == "1" && IPAddress.TryParse(value, out var ip))
            {
                if (!ips.Contains(ip)) ips.Add(ip);
            }
            else if (typeValue == "5")
            {
                cnames.Add(value.TrimEnd('.'));
            }
        }

        if (ips.Count == 0 && cnames.Count > 0)
        {
            foreach (var cname in cnames)
            {
                try
                {
                    ips.AddRange(await QueryAsync(template, cname, ct));
                }
                catch
                {
                    // Try the next CNAME.
                }
            }
        }

        return ips;
    }

    private static async Task<List<IPAddress>> ValidateAsync(
        string host,
        List<IPAddress> ips,
        CancellationToken ct
    )
    {
        var probes = ips
            .Take(6)
            .Select(ip => ValidateIpAsync(host, ip, ct))
            .ToList();
        while (probes.Count > 0)
        {
            var completed = await Task.WhenAny(probes);
            probes.Remove(completed);
            var ip = await completed;
            if (ip is not null)
            {
                return new List<IPAddress> { ip };
            }
        }

        return new List<IPAddress>();
    }

    private static async Task<IPAddress?> ValidateIpAsync(
        string host,
        IPAddress ip,
        CancellationToken ct
    )
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            using var tcp = new TcpClient();
            await tcp.ConnectAsync(ip, 443, timeout.Token);
            await using var ssl = new SslStream(tcp.GetStream());
            await ssl.AuthenticateAsClientAsync(
                new SslClientAuthenticationOptions { TargetHost = host },
                timeout.Token
            );
            return ip;
        }
        catch
        {
            // This IP did not present a valid certificate for the host.
            return null;
        }
    }

    public void Dispose() => _http.Dispose();
}
