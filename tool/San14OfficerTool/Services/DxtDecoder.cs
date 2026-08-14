using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace San14OfficerTool.Services;

internal static class DxtDecoder
{
    public static BitmapSource DecodeG1TPreview(byte[] raw)
    {
        if (raw.Length < 0x40 || raw[0] != (byte)'G' || raw[1] != (byte)'T' || raw[2] != (byte)'1' || raw[3] != (byte)'G')
        {
            throw new InvalidDataException("Not a GT1G texture.");
        }

        if (raw.Length > 1_000_000)
        {
            const int width = 1024;
            const int height = 1024;
            var offset = FindLinearMipStart(raw.Length, width, height, bytesPerBlock: 16);
            return DecodeDxt5(raw.AsSpan(offset), width, height);
        }
        else
        {
            const int width = 512;
            const int height = 512;
            var offset = FindLinearMipStart(raw.Length, width, height, bytesPerBlock: 8);
            return DecodeDxt1(raw.AsSpan(offset), width, height);
        }
    }

    private static int FindLinearMipStart(int rawLength, int width, int height, int bytesPerBlock)
    {
        var mipBytes = CalculateMipChainBytes(width, height, bytesPerBlock);
        var offset = rawLength - mipBytes;
        if (offset < 0 || offset >= rawLength)
        {
            throw new InvalidDataException("Unexpected GT1G texture length.");
        }

        return offset;
    }

    private static int CalculateMipChainBytes(int width, int height, int bytesPerBlock)
    {
        var total = 0;
        while (width >= 4 || height >= 4)
        {
            var blocksWide = Math.Max(1, (width + 3) / 4);
            var blocksHigh = Math.Max(1, (height + 3) / 4);
            total += blocksWide * blocksHigh * bytesPerBlock;
            width /= 2;
            height /= 2;
        }

        return total;
    }

    private static BitmapSource DecodeDxt1(ReadOnlySpan<byte> data, int width, int height)
    {
        var pixels = new byte[width * height * 4];
        var offset = 0;
        var blocksWide = (width + 3) / 4;
        var blocksHigh = (height + 3) / 4;

        for (var by = 0; by < blocksHigh; by++)
        {
            for (var bx = 0; bx < blocksWide; bx++)
            {
                if (offset + 8 > data.Length)
                {
                    break;
                }

                DecodeDxt1ColorBlock(data.Slice(offset, 8), pixels, width, height, bx, by, allowTransparent: true);
                offset += 8;
            }
        }

        return CreateBitmap(pixels, width, height);
    }

    private static BitmapSource DecodeDxt5(ReadOnlySpan<byte> data, int width, int height)
    {
        var pixels = new byte[width * height * 4];
        var offset = 0;
        var blocksWide = (width + 3) / 4;
        var blocksHigh = (height + 3) / 4;

        for (var by = 0; by < blocksHigh; by++)
        {
            for (var bx = 0; bx < blocksWide; bx++)
            {
                if (offset + 16 > data.Length)
                {
                    break;
                }

                var alphas = BuildAlphaPalette(data[offset], data[offset + 1]);
                ulong alphaBits = 0;
                for (var i = 0; i < 6; i++)
                {
                    alphaBits |= (ulong)data[offset + 2 + i] << (8 * i);
                }

                DecodeDxt1ColorBlock(data.Slice(offset + 8, 8), pixels, width, height, bx, by, allowTransparent: false);

                for (var py = 0; py < 4; py++)
                {
                    for (var px = 0; px < 4; px++)
                    {
                        var x = bx * 4 + px;
                        var y = by * 4 + py;
                        if (x >= width || y >= height)
                        {
                            continue;
                        }

                        var pixelIndex = py * 4 + px;
                        var alphaIndex = (int)((alphaBits >> (3 * pixelIndex)) & 0x07);
                        pixels[(y * width + x) * 4 + 3] = alphas[alphaIndex];
                    }
                }

                offset += 16;
            }
        }

        return CreateBitmap(pixels, width, height);
    }

    private static void DecodeDxt1ColorBlock(
        ReadOnlySpan<byte> block,
        byte[] pixels,
        int width,
        int height,
        int bx,
        int by,
        bool allowTransparent)
    {
        var c0 = block[0] | (block[1] << 8);
        var c1 = block[2] | (block[3] << 8);
        var palette = new Rgba[4];
        palette[0] = Rgb565(c0);
        palette[1] = Rgb565(c1);
        if (c0 > c1 || !allowTransparent)
        {
            palette[2] = Rgba.Lerp(palette[0], palette[1], 2, 1, 3);
            palette[3] = Rgba.Lerp(palette[0], palette[1], 1, 2, 3);
        }
        else
        {
            palette[2] = Rgba.Lerp(palette[0], palette[1], 1, 1, 2);
            palette[3] = new Rgba(0, 0, 0, 0);
        }

        var bits = (uint)(block[4] | (block[5] << 8) | (block[6] << 16) | (block[7] << 24));
        for (var py = 0; py < 4; py++)
        {
            for (var px = 0; px < 4; px++)
            {
                var x = bx * 4 + px;
                var y = by * 4 + py;
                if (x >= width || y >= height)
                {
                    continue;
                }

                var index = (int)((bits >> (2 * (py * 4 + px))) & 0x03);
                var color = palette[index];
                var outOffset = (y * width + x) * 4;
                pixels[outOffset + 0] = color.B;
                pixels[outOffset + 1] = color.G;
                pixels[outOffset + 2] = color.R;
                pixels[outOffset + 3] = color.A;
            }
        }
    }

    private static BitmapSource CreateBitmap(byte[] pixels, int width, int height)
    {
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    private static byte[] BuildAlphaPalette(byte a0, byte a1)
    {
        var alphas = new byte[8];
        alphas[0] = a0;
        alphas[1] = a1;
        if (a0 > a1)
        {
            for (var i = 1; i <= 6; i++)
            {
                alphas[i + 1] = (byte)(((7 - i) * a0 + i * a1) / 7);
            }
        }
        else
        {
            for (var i = 1; i <= 4; i++)
            {
                alphas[i + 1] = (byte)(((5 - i) * a0 + i * a1) / 5);
            }

            alphas[6] = 0;
            alphas[7] = 255;
        }

        return alphas;
    }

    private static Rgba Rgb565(int color)
    {
        var r = (byte)(((color >> 11) & 0x1F) * 255 / 31);
        var g = (byte)(((color >> 5) & 0x3F) * 255 / 63);
        var b = (byte)((color & 0x1F) * 255 / 31);
        return new Rgba(r, g, b, 255);
    }

    private readonly record struct Rgba(byte R, byte G, byte B, byte A)
    {
        public static Rgba Lerp(Rgba a, Rgba b, int aw, int bw, int div)
        {
            return new Rgba(
                (byte)((a.R * aw + b.R * bw) / div),
                (byte)((a.G * aw + b.G * bw) / div),
                (byte)((a.B * aw + b.B * bw) / div),
                255);
        }
    }
}