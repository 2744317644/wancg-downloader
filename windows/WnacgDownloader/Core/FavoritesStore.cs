using System.Text.Json;

namespace WnacgDownloader.Core;

public sealed class FavoriteItem
{
    public string Aid { get; set; } = "";
    public string Title { get; set; } = "";
    public string? CoverUrl { get; set; }
    public string PageUrl { get; set; } = "";
    public int? Pages { get; set; }
    public string Category { get; set; } = "";
    public string Uploader { get; set; } = "";
    public string Uploaded { get; set; } = "";
    public string Info { get; set; } = "";
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
    public int LastPage { get; set; }
    public DateTime? LastReadAt { get; set; }
    public string Url => string.IsNullOrWhiteSpace(PageUrl)
        ? $"https://www.wnacg.com/photos-index-aid-{Aid}.html"
        : PageUrl;

    public string MetaLine
    {
        get
        {
            var parts = new List<string>();
            var info = Info?.Trim() ?? "";
            if (
                !string.IsNullOrWhiteSpace(Category)
                && !info.Contains(Category, StringComparison.OrdinalIgnoreCase)
            )
            {
                parts.Add(Category);
            }
            if (!string.IsNullOrWhiteSpace(info))
            {
                parts.Add(info);
            }
            else if (Pages is int pages && pages > 0)
            {
                parts.Add($"{pages}P");
            }
            if (
                !string.IsNullOrWhiteSpace(Uploader)
                && !info.Contains(Uploader, StringComparison.OrdinalIgnoreCase)
            )
            {
                parts.Add(Uploader);
            }
            if (LastPage > 0) parts.Add($"读到第 {LastPage + 1} 页");
            return parts.Count > 0 ? string.Join(" · ", parts) : "已加入收藏";
        }
    }
}

/// <summary>
/// Local favorites list. Kept separate from the library so online works can
/// be bookmarked without downloading them, and bookmarks can be imported as
/// real favorites.
/// </summary>
public static class FavoritesStore
{
    private static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WnacgDownloader"
    );

    private static readonly string FilePath = Path.Combine(Dir, "favorites.json");
    private static readonly object Gate = new();

    public static event EventHandler? Changed;

    public static List<FavoriteItem> Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var items = JsonSerializer.Deserialize<List<FavoriteItem>>(
                    File.ReadAllText(FilePath)
                );
                if (items != null)
                {
                    return items
                        .Where(i => !string.IsNullOrWhiteSpace(i.Aid))
                        .GroupBy(i => i.Aid)
                        .Select(g => g.First())
                        .OrderByDescending(i => i.AddedAt)
                        .ToList();
                }
            }
        }
        catch
        {
            // Corrupt favorites should not stop the app.
        }

        return new List<FavoriteItem>();
    }

    public static void Save(List<FavoriteItem> items)
    {
        lock (Gate)
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(
                FilePath,
                JsonSerializer.Serialize(
                    items,
                    new JsonSerializerOptions { WriteIndented = true }
                )
            );
        }
    }

    public static bool Contains(string aid)
    {
        return Load().Any(i => string.Equals(i.Aid, aid, StringComparison.OrdinalIgnoreCase));
    }

    public static FavoriteItem AddOrUpdate(FavoriteItem item)
    {
        var items = Load();
        var index = items.FindIndex(i =>
            string.Equals(i.Aid, item.Aid, StringComparison.OrdinalIgnoreCase)
        );
        if (index >= 0)
        {
            var existing = items[index];
            existing.Title = string.IsNullOrWhiteSpace(item.Title) ? existing.Title : item.Title;
            existing.CoverUrl = item.CoverUrl ?? existing.CoverUrl;
            existing.PageUrl = string.IsNullOrWhiteSpace(item.PageUrl)
                ? existing.PageUrl
                : item.PageUrl;
            existing.Pages = item.Pages ?? existing.Pages;
            existing.Category = string.IsNullOrWhiteSpace(item.Category)
                ? existing.Category
                : item.Category;
            existing.Uploader = string.IsNullOrWhiteSpace(item.Uploader)
                ? existing.Uploader
                : item.Uploader;
            existing.Uploaded = string.IsNullOrWhiteSpace(item.Uploaded)
                ? existing.Uploaded
                : item.Uploaded;
            existing.Info = string.IsNullOrWhiteSpace(item.Info) ? existing.Info : item.Info;
            items[index] = existing;
            item = existing;
        }
        else
        {
            items.Insert(0, item);
        }

        Save(items);
        Changed?.Invoke(null, EventArgs.Empty);
        return item;
    }

    public static FavoriteItem FromAlbum(AlbumPreview album)
    {
        return new FavoriteItem
        {
            Aid = album.Aid,
            Title = album.Title,
            CoverUrl = album.CoverUrl,
            PageUrl = album.PageUrl,
            Pages = album.Pages,
            Category = album.Category,
            Uploader = album.Uploader,
            Uploaded = album.Uploaded,
            Info = album.MetaLine,
            AddedAt = DateTime.UtcNow,
        };
    }

    public static void Remove(string aid)
    {
        var items = Load();
        if (items.RemoveAll(i => string.Equals(i.Aid, aid, StringComparison.OrdinalIgnoreCase)) > 0)
        {
            Save(items);
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }

    public static void RecordRead(string aid, int pageIndex)
    {
        var items = Load();
        var item = items.FirstOrDefault(i =>
            string.Equals(i.Aid, aid, StringComparison.OrdinalIgnoreCase)
        );
        if (item == null)
        {
            return;
        }

        item.LastPage = Math.Max(0, pageIndex);
        item.LastReadAt = DateTime.UtcNow;
        Save(items);
    }

    /// <summary>
    /// Imports bookmarks as favorites. Each new work is enriched with title,
    /// cover and page count from its public page; failures keep the bookmark
    /// title and URL so the item is still usable.
    /// </summary>
    public static async Task<int> ImportAsync(
        IEnumerable<BookmarkItem> bookmarks,
        CancellationToken ct = default
    )
    {
        var existing = Load().Select(i => i.Aid).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var pending = bookmarks
            .Where(b => !string.IsNullOrWhiteSpace(b.Aid) && !existing.Contains(b.Aid))
            .GroupBy(b => b.Aid)
            .Select(g => g.First())
            .ToList();
        if (pending.Count == 0)
        {
            return 0;
        }

        var gate = new SemaphoreSlim(4);
        var results = new FavoriteItem[pending.Count];
        var tasks = pending.Select(
            async (bookmark, index) =>
            {
                await gate.WaitAsync(ct);
                try
                {
                    try
                    {
                        var preview = await AppServices.Instance.Client.GetPreviewAsync(
                            bookmark.Url,
                            ct
                        );
                        var favorite = FromAlbum(preview);
                        favorite.Aid = bookmark.Aid;
                        favorite.PageUrl = bookmark.Url;
                        results[index] = favorite;
                    }
                    catch
                    {
                        results[index] = new FavoriteItem
                        {
                            Aid = bookmark.Aid,
                            Title = string.IsNullOrWhiteSpace(bookmark.Title)
                                ? $"aid {bookmark.Aid}"
                                : bookmark.Title,
                            PageUrl = bookmark.Url,
                            CoverUrl = null,
                        };
                    }
                }
                finally
                {
                    gate.Release();
                }
            }
        );
        await Task.WhenAll(tasks);

        var items = Load();
        var known = items.Select(i => i.Aid).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = 0;
        foreach (var favorite in results.Where(r => r != null))
        {
            if (known.Add(favorite.Aid))
            {
                items.Insert(0, favorite);
                added++;
            }
        }

        if (added > 0)
        {
            Save(items);
            Changed?.Invoke(null, EventArgs.Empty);
        }

        return added;
    }
}
