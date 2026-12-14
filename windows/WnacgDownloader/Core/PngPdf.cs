using System.IO.Compression;

namespace WnacgDownloader.Core;

internal sealed record PngPdfData(
    int Width,
    int Height,
    bool IsGray,
    byte[] ColorStream,
    byte[]? AlphaStream
);

/// <summary>
/// Decodes the PNG pages returned by wnacg (commonly 8-bit gray+alpha) into
/// unfiltered color and alpha planes, then zlib-compresses them for PDF
/// FlateDecode images. Lossless and dependency-free.
/// </summary>
internal static class PngPdf
{
    public static bool TryRead(byte[] data, out PngPdfData? result)
    {
        result = null;
        if (data.Length < 33 ||
            data[0] != 0x89 || data[1] != 0x50 || data[2] != 0x4E || data[3] != 0x47 ||
            data[4] != 0x0D || data[5] != 0x0A || data[6] != 0x1A || data[7] != 0x0A)
        {
            return false;
        }

        var width = 0;
        var height = 0;
        var bitDepth = 0;
        var colorType = 0;
        var interlace = 0;
        byte[]? palette = null;
        byte[]? transparency = null;
        using var idat = new MemoryStream();

        var pos = 8;
        while (pos + 12 <= data.Length)
        {
            var length = ReadBe32(data, pos);
            if (length < 0 || pos + 12 + length > data.Length)
            {
                return false;
            }

            var type = System.Text.Encoding.ASCII.GetString(data, pos + 4, 4);
            var payload = pos + 8;
            if (type == "IHDR")
            {
                if (length < 13)
                {
                    return false;
                }

                width = ReadBe32(data, payload);
                height = ReadBe32(data, payload + 4);
                bitDepth = data[payload + 8];
                colorType = data[payload + 9];
                interlace = data[payload + 12];
            }
            else if (type == "PLTE" && length > 0)
            {
                palette = data.AsSpan(payload, length).ToArray();
            }
            else if (type == "tRNS")
            {
                transparency = data.AsSpan(payload, length).ToArray();
            }
            else if (type == "IDAT")
            {
                idat.Write(data, payload, length);
            }
            else if (type == "IEND")
            {
                break;
            }

            pos += 12 + length;
        }

        if (width <= 0 || height <= 0 || width > 30000 || height > 30000)
        {
            return false;
        }

        // The site's pages are 8-bit; bit depths 1/2/4 and interlacing are
        // deliberately left to the skip path rather than mis-decoded.
        if (bitDepth != 8 || interlace != 0)
        {
            return false;
        }

        var channels = colorType switch
        {
            0 => 1,
            2 => 3,
            3 => 1,
            4 => 2,
            6 => 4,
            _ => 0,
        };
        if (channels == 0 || idat.Length == 0)
        {
            return false;
        }

        var rowBytes = checked(width * channels);
        var raw = new byte[checked((rowBytes + 1) * height)];
        idat.Position = 0;
        using (var z = new ZLibStream(idat, CompressionMode.Decompress, leaveOpen: true))
        {
            var read = 0;
            while (read < raw.Length)
            {
                var n = z.Read(raw, read, raw.Length - read);
                if (n == 0)
                {
                    break;
                }

                read += n;
            }

            if (read < raw.Length)
            {
                return false;
            }
        }

        var pixels = new byte[checked(rowBytes * height)];
        Unfilter(raw, pixels, width, height, channels);

        var gray = colorType is 0 or 4;
        var outChannels = gray ? 1 : 3;
        var color = new byte[checked(width * height * outChannels)];
        byte[]? alpha = null;

        switch (colorType)
        {
            case 0:
                Buffer.BlockCopy(pixels, 0, color, 0, color.Length);
                break;
            case 2:
                Buffer.BlockCopy(pixels, 0, color, 0, color.Length);
                break;
            case 3:
                if (palette == null || palette.Length < 3)
                {
                    return false;
                }

                alpha = new byte[checked(width * height)];
                for (var i = 0; i < width * height; i++)
                {
                    var index = pixels[i];
                    var p = index * 3;
                    if (p + 3 <= palette.Length)
                    {
                        color[i * 3] = palette[p];
                        color[i * 3 + 1] = palette[p + 1];
                        color[i * 3 + 2] = palette[p + 2];
                    }

                    alpha[i] = transparency != null && index < transparency.Length
                        ? transparency[index]
                        : (byte)255;
                }

                break;
            case 4:
                alpha = new byte[checked(width * height)];
                for (var i = 0; i < width * height; i++)
                {
                    color[i] = pixels[i * 2];
                    alpha[i] = pixels[i * 2 + 1];
                }

                break;
            case 6:
                alpha = new byte[checked(width * height)];
                for (var i = 0; i < width * height; i++)
                {
                    color[i * 3] = pixels[i * 4];
                    color[i * 3 + 1] = pixels[i * 4 + 1];
                    color[i * 3 + 2] = pixels[i * 4 + 2];
                    alpha[i] = pixels[i * 4 + 3];
                }

                break;
        }

        result = new PngPdfData(
            width,
            height,
            gray,
            CompressRows(color, width * outChannels, height),
            alpha != null ? CompressRows(alpha, width, height) : null
        );
        return true;
    }

    private static void Unfilter(
        byte[] raw,
        byte[] pixels,
        int width,
        int height,
        int channels
    )
    {
        var rowBytes = width * channels;
        var bpp = channels;
        for (var y = 0; y < height; y++)
        {
            var src = y * (rowBytes + 1);
            var filter = raw[src++];
            var dst = y * rowBytes;
            for (var x = 0; x < rowBytes; x++)
            {
                int a = x >= bpp ? pixels[dst + x - bpp] : 0;
                int b = y > 0 ? pixels[dst - rowBytes + x] : 0;
                int c = y > 0 && x >= bpp ? pixels[dst - rowBytes + x - bpp] : 0;
                int value = raw[src + x];
                switch (filter)
                {
                    case 0:
                        break;
                    case 1:
                        value += a;
                        break;
                    case 2:
                        value += b;
                        break;
                    case 3:
                        value += (a + b) >> 1;
                        break;
                    case 4:
                        value += Paeth(a, b, c);
                        break;
                }

                pixels[dst + x] = (byte)value;
            }
        }
    }

    private static int Paeth(int a, int b, int c)
    {
        var p = a + b - c;
        var pa = Math.Abs(p - a);
        var pb = Math.Abs(p - b);
        var pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc)
        {
            return a;
        }

        return pb <= pc ? b : c;
    }

    private static byte[] CompressRows(byte[] rows, int rowBytes, int height)
    {
        var filtered = new byte[checked((rowBytes + 1) * height)];
        for (var y = 0; y < height; y++)
        {
            var dst = y * (rowBytes + 1);
            filtered[dst] = 0;
            Buffer.BlockCopy(rows, y * rowBytes, filtered, dst + 1, rowBytes);
        }

        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true))
        {
            z.Write(filtered);
        }

        return ms.ToArray();
    }

    private static int ReadBe32(byte[] data, int offset) =>
        (data[offset] << 24) |
        (data[offset + 1] << 16) |
        (data[offset + 2] << 8) |
        data[offset + 3];
}
