using System.Text.RegularExpressions;

namespace WnacgDownloader.Core;

public sealed class HomeAlbum
{
    public string Aid { get; set; } = "";
    public string Title { get; set; } = "";
    public string? CoverUrl { get; set; }
    public string Info { get; set; } = "";
    public int? Pages { get; set; }
    public string Date { get; set; } = "";
    public string PageUrl { get; set; } = "";
}

public sealed class HomeSection
{
    public string Title { get; set; } = "";
    public List<HomeAlbum> Albums { get; set; } = new();
    public string? MoreUrl { get; set; }
}

/// <summary>
/// Parses the parts of the public wnacg pages that the online browser needs:
/// the home page's imgBox sections, category/search card lists and next link.
/// Mirrors the iOS HomeParser so both clients follow the same structure.
/// </summary>
public static class HomeParser
{
    public const string BaseUrl = "https://www.wnacg.com/";

    public static List<HomeSection> Parse(string html)
    {
        // Current desktop home page: .title_h2 + .r followed by a
        // .gallary_wrap list of .gallary_item cards.
        var modern = new List<HomeSection>();
        var seenModern = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sectionRegex = new Regex(
            "<div class=\"title_h2\">(.*?)</div>\\s*<div class=\"r\">(.*?)</div>(.*?)(?=<div class=\"title_h2\">|</body>)",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant
        );
        foreach (Match match in sectionRegex.Matches(html))
        {
            var titleHtml = Regex.Replace(
                match.Groups[1].Value,
                "\\s*</?em>\\s*",
                "",
                RegexOptions.IgnoreCase
            );
            var title = HtmlParser.Clean(titleHtml);
            if (title.Length == 0 || !seenModern.Add(title))
            {
                continue;
            }

            var albums = ParseCards(match.Groups[3].Value);
            if (albums.Count == 0)
            {
                continue;
            }

            var moreRaw = HtmlParser.First("<a[^>]+href=\"([^\"]+)\"", match.Groups[2].Value);
            modern.Add(
                new HomeSection
                {
                    Title = title,
                    Albums = albums,
                    MoreUrl = string.IsNullOrWhiteSpace(moreRaw) ? null : ResolveUrl(moreRaw),
                }
            );
        }
        if (modern.Count > 0)
        {
            return modern;
        }

        var blocks = Blocks(
            "<div class=\"imgBox\">(.*?)(?=<div class=\"(?:imgBox|sh)\">|</body>)",
            html
        );
        var sections = new List<HomeSection>();
        var seenTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var block in blocks)
        {
            var title = HtmlParser.First("<span class=\"Title\">(.*?)</span>", block);
            title = string.IsNullOrWhiteSpace(title) ? "" : HtmlParser.Clean(title);
            if (title.Length == 0 || !seenTitles.Add(title))
            {
                continue;
            }

            var albums = ParseCards(block);
            if (albums.Count == 0)
            {
                continue;
            }

            var moreRaw = HtmlParser.First(
                "<div class=\"Sub_H2\"[^>]*>.*?<a href=\"([^\"]+)\"",
                block
            );
            sections.Add(
                new HomeSection
                {
                    Title = title,
                    Albums = albums,
                    MoreUrl = string.IsNullOrWhiteSpace(moreRaw)
                        ? null
                        : ResolveUrl(moreRaw),
                }
            );
        }

        return sections;
    }

    public static List<HomeAlbum> ParseCards(string html)
    {
        var albums = new List<HomeAlbum>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var card in Blocks("<li[^>]*>(.*?)</li>", html))
        {
            var aid = HtmlParser.First("photos-index-aid-(\\d+)\\.html", card);
            if (string.IsNullOrWhiteSpace(aid) || !seen.Add(aid))
            {
                continue;
            }

            var title =
                HtmlParser.First("<a class=\"txtA\"[^>]*>(.*?)</a>", card)
                ?? HtmlParser.First(
                    "<div class=\"title\"[^>]*>\\s*<a[^>]*>(.*?)</a>",
                    card
                )
                ?? HtmlParser.First(
                    "<a class=\"ImgA[^\"]*\"[^>]*>.*?<span[^>]*>(.*?)</span>",
                    card
                );
            if (string.IsNullOrWhiteSpace(title))
            {
                title = HtmlParser.First("<img[^>]+alt=\"([^\"]*)\"", card);
            }
            title = string.IsNullOrWhiteSpace(title) ? "" : HtmlParser.Clean(title);
            if (title.Length == 0)
            {
                continue;
            }

            var info =
                HtmlParser.First("<span class=\"info\">(.*?)</span>", card)
                ?? HtmlParser.First("<div class=\"info_col\"[^>]*>(.*?)</div>", card);
            info = string.IsNullOrWhiteSpace(info) ? "" : HtmlParser.Clean(info);
            var coverRaw = HtmlParser.First("<img[^>]+src=\"([^\"]+)\"", card);
            var pages = HtmlParser.First("(\\d+)\\s*[張张]", info);
            var date = HtmlParser.First("(\\d{4}-\\d{2}-\\d{2})", info);
            albums.Add(
                new HomeAlbum
                {
                    Aid = aid,
                    Title = title,
                    CoverUrl = HtmlParser.NormalizeUrl(coverRaw),
                    Info = info,
                    Pages = int.TryParse(pages, out var p) ? p : null,
                    Date = date ?? "",
                    PageUrl = $"https://www.wnacg.com/photos-index-aid-{aid}.html",
                }
            );
        }

        return albums;
    }

    public static string? NextPageUrl(string html, string current)
    {
        var href =
            HtmlParser.First("<span class=\"next\"><a href=\"([^\"]+)\"", html)
            ?? HtmlParser.First(
                "<span class=\"thispage\">.*?</span>\\s*<a href=\"([^\"]+)\"",
                html
            );
        return string.IsNullOrWhiteSpace(href) ? null : ResolveUrl(href, current);
    }

    public static string SearchUrl(string query)
    {
        return "https://www.wnacg.com/search/index.php?q="
            + Uri.EscapeDataString(query.Trim())
            + "&m=&syn=yes&f=_all&s=create_time_DESC";
    }

    public static string? ResolveUrl(string? href, string? current = null)
    {
        if (string.IsNullOrWhiteSpace(href))
        {
            return null;
        }

        var normalized = HtmlParser.NormalizeUrl(href);
        if (normalized == null)
        {
            return null;
        }

        if (Uri.TryCreate(current ?? BaseUrl, UriKind.Absolute, out var baseUri))
        {
            if (Uri.TryCreate(baseUri, normalized, out var combined))
            {
                return combined.AbsoluteUri;
            }
        }

        return normalized;
    }

    private static List<string> Blocks(string pattern, string text)
    {
        var values = new List<string>();
        foreach (Match match in HtmlParser.Rx(pattern).Matches(text))
        {
            values.Add(match.Groups.Count > 1 ? match.Groups[1].Value : match.Value);
        }

        return values;
    }
}
