using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace WnacgDownloader.Core;

/// <summary>
/// Builds small covers for older library entries that only have a bare PDF/ZIP
/// on disk. Covers are cached outside the download directory so the library
/// never modifies the user's files.
/// </summary>
public static class CoverCache
{
    private const int PdfScanBytes = 4 * 1024 * 1024;
    private const int MaxCoverBytes = 32 * 1024 * 1024;
    private const string CacheFolderName = "covers";

    private static readonly string CacheDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WnacgDownloader",
        CacheFolderName
    );

    private static readonly SemaphoreSlim Gate = new(3, 3);

    public static async Task<string?> GetOrCreateAsync(LibraryItem item)
    {
        if (item.CoverPath != null && File.Exists(item.CoverPath))
        {
            return item.CoverPath;
        }

        if (item.HasPdf == false && item.HasZip == false)
        {
            // Folder downloads usually already have a cover.jpg or first image.
            return LibraryStore.GetLocalImages(item).FirstOrDefault();
        }

        var key = CacheKey(item);
        var cached = FindCached(key);
        if (cached != null)
        {
            return cached;
        }

        await Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            cached = FindCached(key);
            if (cached != null)
            {
                return cached;
            }

            var bytes = item.HasPdf
                ? TryExtractPdfCover(item.PdfPath)
                : null;
            if (bytes == null && item.HasZip)
            {
                bytes = TryExtractZipCover(item.ZipPath);
            }

            if (bytes == null || bytes.Length == 0)
            {
                return null;
            }

            Directory.CreateDirectory(CacheDirectory);
            var extension = DetectExtension(bytes);
            var output = Path.Combine(CacheDirectory, key + extension);
            var temporary = output + ".tmp";
            await File.WriteAllBytesAsync(temporary, bytes).ConfigureAwait(false);
            File.Move(temporary, output, overwrite: true);
            return output;
        }
        catch (Exception ex)
        {
            AppDiagnostics.Exception("cover-cache", ex);
            return null;
        }
        finally
        {
            Gate.Release();
        }
    }

    private static string CacheKey(LibraryItem item)
    {
        var input = $"{item.StateKey}|{item.Modified.Ticks}|{item.Bytes}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash)[..24].ToLowerInvariant();
    }

    private static string? FindCached(string key)
    {
        try
        {
            if (!Directory.Exists(CacheDirectory))
            {
                return null;
            }

            return Directory
                .EnumerateFiles(CacheDirectory, key + ".*")
                .FirstOrDefault(path => !path.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// The app's PDF writer embeds every page as an unmodified JPEG stream.
    /// The first page is the first /DCTDecode object, so a short prefix is
    /// enough to recover a cover without rendering or parsing the whole PDF.
    /// </summary>
    private static byte[]? TryExtractPdfCover(string? pdfPath)
    {
        if (string.IsNullOrWhiteSpace(pdfPath) || !File.Exists(pdfPath))
        {
            return null;
        }

        try
        {
            using var stream = File.OpenRead(pdfPath);
            var length = (int)Math.Min(stream.Length, PdfScanBytes);
            var buffer = new byte[length];
            var read = 0;
            while (read < length)
            {
                var chunk = stream.Read(buffer, read, length - read);
                if (chunk <= 0) break;
                read += chunk;
            }

            if (read <= 0) return null;
            if (read < buffer.Length) Array.Resize(ref buffer, read);

            var dct = IndexOf(buffer, Encoding.ASCII.GetBytes("/DCTDecode"), 0);
            if (dct < 0) return null;
            var streamStart = IndexOf(buffer, Encoding.ASCII.GetBytes("\nstream\n"), dct);
            if (streamStart < 0) return null;
            var jpegStart = IndexOf(buffer, new byte[] { 0xFF, 0xD8, 0xFF }, streamStart);
            if (jpegStart < 0) return null;
            var jpegEnd = IndexOf(buffer, new byte[] { 0xFF, 0xD9 }, jpegStart + 3);
            if (jpegEnd < 0) return null;
            jpegEnd += 2;
            var size = jpegEnd - jpegStart;
            if (size <= 0 || size > MaxCoverBytes) return null;
            var cover = new byte[size];
            Buffer.BlockCopy(buffer, jpegStart, cover, 0, size);
            return cover;
        }
        catch
        {
            return null;
        }
    }

    private static byte[]? TryExtractZipCover(string? zipPath)
    {
        if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
        {
            return null;
        }

        try
        {
            using var archive = ZipFile.OpenRead(zipPath);
            var entry = archive
                .Entries
                .Where(e =>
                {
                    var extension = Path.GetExtension(e.FullName).ToLowerInvariant();
                    return extension is ".jpg" or ".jpeg" or ".png";
                })
                .Where(e => e.Length > 0 && e.Length <= MaxCoverBytes)
                .OrderBy(e => e.FullName, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
            if (entry == null) return null;

            using var entryStream = entry.Open();
            using var memory = new MemoryStream();
            entryStream.CopyTo(memory);
            return memory.ToArray();
        }
        catch
        {
            return null;
        }
    }

    private static string DetectExtension(byte[] bytes)
    {
        if (bytes.Length >= 3 &&
            bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return ".jpg";
        }

        if (bytes.Length >= 8 &&
            bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
        {
            return ".png";
        }

        return ".img";
    }

    private static int IndexOf(byte[] haystack, byte[] needle, int start)
    {
        if (needle.Length == 0 || haystack.Length < needle.Length) return -1;
        var last = haystack.Length - needle.Length;
        for (var i = Math.Max(0, start); i <= last; i++)
        {
            if (haystack[i] != needle[0]) continue;
            var match = true;
            for (var j = 1; j < needle.Length; j++)
            {
                if (haystack[i + j] != needle[j])
                {
                    match = false;
                    break;
                }
            }

            if (match) return i;
        }

        return -1;
    }
}
