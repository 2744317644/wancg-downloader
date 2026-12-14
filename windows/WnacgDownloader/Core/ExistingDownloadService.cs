using System.Text;

namespace WnacgDownloader.Core;

/// <summary>
/// Finds works that are already present in the local library so batch and
/// single downloads can skip them instead of creating duplicate folders.
/// </summary>
public static class ExistingDownloadService
{
    public static async Task<LibraryItem?> FindAsync(
        AppSettings settings,
        string? aid,
        string? title
    )
    {
        try
        {
            var items = await Task.Run(() => LibraryStore.Scan(settings));
            return Find(items, aid, title);
        }
        catch
        {
            return null;
        }
    }

    public static LibraryItem? Find(
        IReadOnlyList<LibraryItem> items,
        string? aid,
        string? title
    )
    {
        aid = aid?.Trim() ?? "";
        if (aid.Length > 0)
        {
            var byAid = items.FirstOrDefault(i =>
                string.Equals(i.Aid?.Trim(), aid, StringComparison.OrdinalIgnoreCase));
            if (byAid != null)
            {
                return byAid;
            }
        }

        var key = NormalizeTitle(title);
        if (key.Length == 0)
        {
            return null;
        }

        // Only fall back to the title for old archives that do not carry an
        // aid in their info.txt. Two works sharing a title but different aids
        // are still distinct downloads.
        return items.FirstOrDefault(i =>
            (string.IsNullOrWhiteSpace(i.Aid)
                || aid.Length == 0
                || string.Equals(i.Aid.Trim(), aid, StringComparison.OrdinalIgnoreCase))
            && NormalizeTitle(i.Title) == key);
    }

    public static string NormalizeTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return "";
        }

        var builder = new StringBuilder(title.Length);
        foreach (var ch in title)
        {
            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(char.ToLowerInvariant(ch));
            }
        }

        return builder.ToString();
    }
}
