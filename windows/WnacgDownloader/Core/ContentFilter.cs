using System.Text.RegularExpressions;

namespace WnacgDownloader.Core;

/// <summary>
/// Client-side content filters for the online browser. The wnacg list pages do
/// not expose a language field, so the language is inferred from the usual
/// translation markers in the title (same heuristic as the iOS client).
/// Blocked tags are matched against the title, info line and detail metadata.
/// </summary>
public static class ContentFilter
{
    public const string All = "all";
    public const string Translated = "translated";
    public const string Japanese = "japanese";

    private static readonly string[] TranslatedMarkers =
    {
        "中国翻訳", "中国翻译", "中文", "漢化", "汉化", "翻譯", "翻译",
        "中文版", "中国語", "chinese", "translated", "漢化組", "汉化组",
    };

    private static readonly string[] AiMarkers =
    {
        "ai生成", "aiイラスト", "aiグラビア", "ai美女", "ai画像",
        "ai写真", "aiアート", "aiヌード", "aiコスプレ", "aiチャット",
        "ai着せ替え", "ai绘画", "ai绘图", "ai繪圖", "ai艺术",
        "ai藝術", "ai作品", "ai漫画", "ai漫畫", "ai插画",
        "ai插畫", "ai寫真", "ai图集", "ai圖集", "ai art",
        "ai-art", "ai generated", "ai-generated", "ai girl", "ai model",
        "生成ai", "ai画像生成", "aiイラスト生成", "ai写真集",
        "aiヌード写真", "aiエロ", "aiフェラ", "aiセックス",
        "aiおっぱい", "aiちんこ", "ai彼女", "ai少女", "ai制服",
        "ai巨乳", "ai爆乳", "ai裸", "ai全裸", "aiエッチ",
        "aiセクシー", "aiランジェリー", "ai水着", "ai着エロ",
        "ai脱衣", "aiポートレート", "aiフォト", "aiモデル",
        "ai美少女", "ai人妻", "ai痴女", "ai寝取られ", "ai同人",
        "ai画集", "aiヘアヌード", "ai porn", "ai nude", "ai hentai",
        "ai waifu", "ai anime", "ai cosplay", "ai gravure",
        "ai women", "ai woman", "ai image", "ai images", "ai gallery",
        "ai illustration", "ai图集", "ai图片", "ai圖片", "ai图像",
        "ai圖像", "ai创作", "ai創作", "ai模特", "ai换脸", "ai換臉",
        "ai脫衣", "ai裸照", "ai色图", "ai色圖", "ai涩图", "ai澀圖",
        "ai黄图", "ai黃圖", "ai生成画像", "ai生成圖片",
    };

    private static readonly Regex AiTokenRegex = new(
        "(^|[\\s\\[\\]【】()（）_-])ai($|[\\s\\[\\]【】()（）_-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled
    );

    public static string DetectLanguage(string? title)
    {
        var text = (title ?? "").ToLowerInvariant();
        foreach (var marker in TranslatedMarkers)
        {
            if (text.Contains(marker.ToLowerInvariant(), StringComparison.Ordinal))
            {
                return Translated;
            }
        }
        return Japanese;
    }

    public static bool IsAI(string? title)
    {
        var text = (title ?? "").ToLowerInvariant();
        foreach (var marker in AiMarkers)
        {
            if (text.Contains(marker, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return AiTokenRegex.IsMatch(text);
    }

    public static bool IsVisible(HomeAlbum album, AppSettings settings)
    {
        return IsVisible(album.Title, album.Info, settings);
    }

    public static bool IsVisible(LibraryItem item, AppSettings settings)
    {
        return IsVisible(item.Title, item.Category, settings);
    }

    public static bool IsVisible(AlbumPreview album, AppSettings settings)
    {
        var extra = string.Join(
            " ",
            new[] { album.Category, album.Uploader, album.Uploaded }
                .Concat(album.Tags)
        );
        return IsVisible(album.Title, extra, settings);
    }

    public static bool IsVisible(string? title, string? extra, AppSettings settings)
    {
        title ??= "";
        extra ??= "";

        var language = string.IsNullOrWhiteSpace(settings.LanguageFilter)
            ? All
            : settings.LanguageFilter;
        if (language == Translated && DetectLanguage(title) != Translated)
        {
            return false;
        }
        if (language == Japanese && DetectLanguage(title) != Japanese)
        {
            return false;
        }

        if (settings.HideAI && IsAI(title))
        {
            return false;
        }

        if (settings.BlockedTags != null)
        {
            foreach (var raw in settings.BlockedTags)
            {
                var tag = (raw ?? "").Trim();
                if (tag.Length == 0)
                {
                    continue;
                }
                if (
                    title.Contains(tag, StringComparison.OrdinalIgnoreCase)
                    || extra.Contains(tag, StringComparison.OrdinalIgnoreCase)
                )
                {
                    return false;
                }
            }
        }

        return true;
    }
}
