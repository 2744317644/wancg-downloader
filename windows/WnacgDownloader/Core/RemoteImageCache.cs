using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace WnacgDownloader.Core;

/// <summary>
/// Small disk + memory cache for online covers and reader pages. Disk files
/// are content-addressed by URL; a negative result is not cached so a retry
/// can recover after a transient network failure.
/// </summary>
public static class RemoteImageCache
{
    private static readonly ConcurrentDictionary<string, byte[]> Memory = new();
    private static readonly SemaphoreSlim Gate = new(4, 4);
    private static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WnacgDownloader",
        "image-cache"
    );

    public static async Task<byte[]?> GetAsync(
        string url,
        string? referer,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        url = url.Replace("http://", "https://", StringComparison.OrdinalIgnoreCase);
        if (Memory.TryGetValue(url, out var cached))
        {
            return cached;
        }

        var file = Path.Combine(Dir, Key(url));
        try
        {
            if (File.Exists(file))
            {
                var disk = await File.ReadAllBytesAsync(file, ct);
                if (disk.Length > 64)
                {
                    Memory[url] = disk;
                    return disk;
                }
            }
        }
        catch
        {
            // Treat cache misses as cache misses.
        }

        await Gate.WaitAsync(ct);
        try
        {
            if (Memory.TryGetValue(url, out cached))
            {
                return cached;
            }

            var bytes = await AppServices.Instance.Client.GetBytesAsync(url, referer, ct);
            if (bytes.Length == 0)
            {
                return null;
            }

            Memory[url] = bytes;
            try
            {
                Directory.CreateDirectory(Dir);
                await File.WriteAllBytesAsync(file, bytes, ct);
            }
            catch
            {
                // A read-only cache directory must not break browsing.
            }

            return bytes;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }
        finally
        {
            Gate.Release();
        }
    }

    public static bool IsCached(string url)
    {
        return Memory.ContainsKey(url) || File.Exists(Path.Combine(Dir, Key(url)));
    }

    private static string Key(string url)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(url));
        return Convert.ToHexString(hash)[..32].ToLowerInvariant();
    }
}
