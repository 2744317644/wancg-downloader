using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace WnacgDownloader.Core;

/// <summary>
/// Decodes WebP pages (some wnacg ZIPs ship lossy VP8 images alongside JPEGs)
/// with the managed ImageSharp decoder, re-encodes them as PNG, and hands the
/// result to the existing lossless PNG-to-PDF path.
/// </summary>
internal static class WebpPdf
{
    public static bool TryRead(byte[] data, out PngPdfData? result)
    {
        result = null;
        if (data.Length < 12 ||
            data[0] != (byte)'R' || data[1] != (byte)'I' ||
            data[2] != (byte)'F' || data[3] != (byte)'F' ||
            data[8] != (byte)'W' || data[9] != (byte)'E' ||
            data[10] != (byte)'B' || data[11] != (byte)'P')
        {
            return false;
        }

        try
        {
            using var input = new MemoryStream(data, writable: false);
            using var image = Image.Load<Rgba32>(input);
            using var png = new MemoryStream();
            image.SaveAsPng(png);
            if (!PngPdf.TryRead(png.ToArray(), out var pngData) || pngData == null)
            {
                return false;
            }

            result = pngData;
            return true;
        }
        catch
        {
            return false;
        }
    }
}
