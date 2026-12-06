using System.Text.Json;

namespace WnacgDownloader.Core;

/// <summary>
/// One downloaded work on disk. The downloader writes a folder per album plus
/// an optional PDF/ZIP next to it; the library is simply a view over that
/// directory, so it stays correct even if the user reorganises files by hand.
/// </summary>
public sealed class LibraryItem
{
    public string FolderPath { get; set; } = "";
    public string Title { get; set; } = "未命名作品";
    public string Aid { get; set; } = "";
    public string Category { get; set; } = "";
    public string? CoverPath { get; set; }
    public string? PdfPath { get; set; }
    public string? ZipPath { get; set; }
    public string? SourceFile { get; set; }

    public string StateKey =>
        !string.IsNullOrWhiteSpace(SourceFile) ? SourceFile! : FolderPath;
    public int PageCount { get; set; }
    public long Bytes { get; set; }
    public DateTime Modified { get; set; }
    public DateTime? LastReadAt { get; set; }
    public int LastPage { get; set; }

    public bool HasImages => PageCount > 0;
    public bool HasPdf => !string.IsNullOrWhiteSpace(PdfPath);
    public bool HasZip => !string.IsNullOrWhiteSpace(ZipPath);

    public string FormatText
    {
        get
        {
            var parts = new List<string>();
            if (HasPdf) parts.Add("PDF");
            if (PageCount > 0) parts.Add($"{PageCount}P");
            if (HasZip) parts.Add("ZIP");
            return string.Join(" · ", parts);
        }
    }

    public string MetaText
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Category)) parts.Add(Category);
            parts.Add(FormatText);
            parts.Add(FormatSize(Bytes));
            return string.Join(" · ", parts.Where(x => !string.IsNullOrWhiteSpace(x)));
        }
    }

    public static string FormatSize(long bytes)
    {
        if (bytes <= 0) return "0 B";
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        var value = (double)bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return $"{value:0.#} {units[unit]}";
    }
}

public sealed class ReadingState
{
    public DateTime LastReadAt { get; set; }
    public int LastPage { get; set; }
}

public sealed class LibraryState
{
    public Dictionary<string, ReadingState> Reading { get; set; } = new();
}

public sealed class LibraryCache
{
    public int Version { get; set; }
    public string Root { get; set; } = "";
    public DateTime SavedAt { get; set; }
    public List<LibraryItem> Items { get; set; } = new();
}

public static class LibraryStore
{
    private static readonly string StateDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WnacgDownloader"
    );

    private static readonly string StatePath = Path.Combine(StateDirectory, "library.json");
    private static readonly string CachePath = Path.Combine(StateDirectory, "library-cache.json");
    private const int CacheVersion = 1;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
    };

    private static readonly string[] ImageExtensions =
    {
        ".jpg", ".jpeg", ".png", ".webp", ".bmp", ".gif", ".avif", ".pug",
    };

    public static bool IsImage(string path) =>
        ImageExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    public static Task<List<LibraryItem>> ScanAsync(AppSettings settings) =>
        Task.Run(() => Scan(settings));

    public static List<LibraryItem> Scan(AppSettings settings)
    {
        var root = SettingsStore.Expand(settings.DownloadDirectory);
        var items = new List<LibraryItem>();
        if (!Directory.Exists(root))
        {
            return items;
        }

        var state = LoadState();
        var consumed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string[] dirs;
        try
        {
            dirs = Directory.GetDirectories(root);
        }
        catch
        {
            return items;
        }

        foreach (var dir in dirs)
        {
            try
            {
                var name = Path.GetFileName(dir);
                if (string.IsNullOrWhiteSpace(name) || name.StartsWith("."))
                {
                    continue;
                }

                var cover = Path.Combine(dir, "cover.jpg");
                var images = Directory
                    .GetFiles(dir)
                    .Where(IsImage)
                    .Where(p => !string.Equals(
                        Path.GetFullPath(p),
                        Path.GetFullPath(cover),
                        StringComparison.OrdinalIgnoreCase))
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                var info = ReadInfo(dir);
                var pdf = FindSibling(root, name, ".pdf");
                var zip = FindSibling(root, name, ".zip");
                if (pdf != null) consumed.Add(Path.GetFullPath(pdf));
                if (zip != null) consumed.Add(Path.GetFullPath(zip));
                if (images.Count == 0 && pdf == null && zip == null && !File.Exists(cover))
                {
                    continue;
                }

                long bytes = 0;
                try
                {
                    bytes = new DirectoryInfo(dir)
                        .EnumerateFiles("*", SearchOption.AllDirectories)
                        .Sum(f => f.Length);
                    if (pdf != null) bytes += new FileInfo(pdf).Length;
                    if (zip != null) bytes += new FileInfo(zip).Length;
                }
                catch
                {
                    // Size is decorative; never fail a scan over it.
                }

                var key = NormalizeKey(dir);
                state.Reading.TryGetValue(key, out var reading);
                items.Add(
                    new LibraryItem
                    {
                        FolderPath = dir,
                        Title = info.TryGetValue("标题", out var title) && !string.IsNullOrWhiteSpace(title)
                            ? title
                            : name,
                        Aid = info.TryGetValue("aid", out var aid) ? aid : "",
                        Category = info.TryGetValue("分类", out var category) ? category : "",
                        CoverPath = File.Exists(cover)
                            ? cover
                            : images.FirstOrDefault(),
                        PdfPath = pdf,
                        ZipPath = zip,
                        PageCount = images.Count,
                        Bytes = bytes,
                        Modified = Directory.GetLastWriteTimeUtc(dir),
                        LastReadAt = reading?.LastReadAt,
                        LastPage = reading?.LastPage ?? 0,
                    }
                );
            }
            catch
            {
                // A locked or permission-denied folder should not break the
                // whole library.
            }
        }

        // Older downloads are left as bare PDF/ZIP files in the download
        // root, so treat those as standalone works too. Pair a PDF and ZIP
        // sharing one base name into a single library item.
        try
        {
            var standalone = Directory
                .GetFiles(root)
                .Where(p =>
                {
                    var extension = Path.GetExtension(p).ToLowerInvariant();
                    return extension is ".pdf" or ".zip";
                })
                .Where(p => !consumed.Contains(Path.GetFullPath(p)))
                .Where(p => !Path.GetFileName(p).StartsWith("."))
                .GroupBy(
                    p => Path.GetFileNameWithoutExtension(p),
                    StringComparer.OrdinalIgnoreCase
                );

            foreach (var group in standalone)
            {
                var files = group.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
                var pdf = files.FirstOrDefault(
                    p => string.Equals(Path.GetExtension(p), ".pdf", StringComparison.OrdinalIgnoreCase)
                );
                var zip = files.FirstOrDefault(
                    p => string.Equals(Path.GetExtension(p), ".zip", StringComparison.OrdinalIgnoreCase)
                );
                if (pdf == null && zip == null)
                {
                    continue;
                }

                var source = pdf ?? zip!;
                var key = NormalizeKey(source);
                state.Reading.TryGetValue(key, out var reading);
                long bytes = 0;
                var modified = DateTime.MinValue;
                foreach (var file in files)
                {
                    try
                    {
                        var fileInfo = new FileInfo(file);
                        bytes += fileInfo.Length;
                        if (fileInfo.LastWriteTimeUtc > modified)
                        {
                            modified = fileInfo.LastWriteTimeUtc;
                        }
                    }
                    catch
                    {
                        // Ignore an individual unreadable file.
                    }
                }

                items.Add(
                    new LibraryItem
                    {
                        FolderPath = root,
                        SourceFile = source,
                        Title = group.Key.Trim(),
                        PdfPath = pdf,
                        ZipPath = zip,
                        Bytes = bytes,
                        Modified = modified,
                        LastReadAt = reading?.LastReadAt,
                        LastPage = reading?.LastPage ?? 0,
                    }
                );
            }
        }
        catch
        {
            // A root-level file list failure should not hide folder works.
        }

        var result = items
            .OrderByDescending(x => x.LastReadAt ?? DateTime.MinValue)
            .ThenByDescending(x => x.Modified)
            .ToList();
        SaveCache(root, result);
        return result;
    }

    /// <summary>Fast startup view of the last complete scan; the caller still rescans.</summary>
    public static List<LibraryItem> TryLoadCache(AppSettings settings)
    {
        try
        {
            var root = SettingsStore.Expand(settings.DownloadDirectory);
            if (!File.Exists(CachePath))
            {
                return new List<LibraryItem>();
            }

            var cache = JsonSerializer.Deserialize<LibraryCache>(
                File.ReadAllText(CachePath),
                JsonOptions
            );
            if (
                cache == null
                || cache.Version != CacheVersion
                || !string.Equals(
                    Path.GetFullPath(cache.Root),
                    Path.GetFullPath(root),
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return new List<LibraryItem>();
            }

            return cache.Items;
        }
        catch
        {
            return new List<LibraryItem>();
        }
    }

    private static void SaveCache(string root, List<LibraryItem> items)
    {
        try
        {
            Directory.CreateDirectory(StateDirectory);
            var cache = new LibraryCache
            {
                Version = CacheVersion,
                Root = root,
                SavedAt = DateTime.UtcNow,
                Items = items,
            };
            File.WriteAllText(CachePath, JsonSerializer.Serialize(cache, JsonOptions));
        }
        catch
        {
            // The cache only affects startup speed; scanning still produces the truth.
        }
    }

    public static ReadingState? GetReading(string folder)
    {
        var state = LoadState();
        return state.Reading.TryGetValue(NormalizeKey(folder), out var reading) ? reading : null;
    }

    public static void RecordRead(string folder, int page)
    {
        try
        {
            Directory.CreateDirectory(StateDirectory);
            var state = LoadState();
            state.Reading[NormalizeKey(folder)] = new ReadingState
            {
                LastReadAt = DateTime.UtcNow,
                LastPage = Math.Max(0, page),
            };
            File.WriteAllText(StatePath, JsonSerializer.Serialize(state, JsonOptions));
        }
        catch
        {
            // Reading progress is a convenience, not critical data.
        }
    }

    public static List<string> GetLocalImages(LibraryItem item)
    {
        if (!string.IsNullOrWhiteSpace(item.SourceFile))
        {
            return new List<string>();
        }

        try
        {
            var cover = Path.Combine(item.FolderPath, "cover.jpg");
            return Directory
                .GetFiles(item.FolderPath)
                .Where(IsImage)
                .Where(p => !string.Equals(
                    Path.GetFullPath(p),
                    Path.GetFullPath(cover),
                    StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return new List<string>();
        }
    }

    private static LibraryState LoadState()
    {
        try
        {
            if (File.Exists(StatePath))
            {
                return JsonSerializer.Deserialize<LibraryState>(File.ReadAllText(StatePath))
                    ?? new LibraryState();
            }
        }
        catch
        {
            // Corrupt state should not hide the library.
        }

        return new LibraryState();
    }

    private static string NormalizeKey(string path) =>
        Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    private static string? FindSibling(string root, string name, string extension)
    {
        var exact = Path.Combine(root, name + extension);
        if (File.Exists(exact))
        {
            return exact;
        }

        try
        {
            return Directory
                .GetFiles(root, name + "*" + extension)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    private static Dictionary<string, string> ReadInfo(string folder)
    {
        var result = new Dictionary<string, string>();
        var path = Path.Combine(folder, "info.txt");
        if (!File.Exists(path))
        {
            return result;
        }

        try
        {
            foreach (var line in File.ReadAllLines(path))
            {
                var index = line.IndexOf('：');
                if (index <= 0) index = line.IndexOf(':');
                if (index <= 0) continue;
                var key = line[..index].Trim();
                var value = line[(index + 1)..].Trim();
                if (key.Length > 0) result[key] = value;
            }
        }
        catch
        {
            // info.txt is optional.
        }

        return result;
    }
}
