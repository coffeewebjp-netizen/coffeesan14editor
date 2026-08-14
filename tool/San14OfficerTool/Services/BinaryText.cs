using System.Globalization;
using System.Text;

namespace San14OfficerTool.Services;

internal static class BinaryText
{
    public static ushort ReadUInt16(byte[] bytes, int offset)
    {
        return (ushort)(bytes[offset] | (bytes[offset + 1] << 8));
    }

    public static void WriteUInt16(byte[] bytes, int offset, int value)
    {
        bytes[offset] = (byte)(value & 0xFF);
        bytes[offset + 1] = (byte)((value >> 8) & 0xFF);
    }

    public static string ReadFixedUtf16(byte[] bytes, int offset, int maxChars)
    {
        var builder = new StringBuilder(maxChars);
        for (var i = 0; i < maxChars; i++)
        {
            var code = ReadUInt16(bytes, offset + i * 2);
            if (code == 0)
            {
                break;
            }

            builder.Append((char)code);
        }

        return builder.ToString();
    }

    public static void WriteFixedUtf16(byte[] bytes, int offset, int maxChars, string? value, bool reserveTerminator = true)
    {
        var text = value ?? string.Empty;
        var textCapacity = reserveTerminator ? Math.Max(0, maxChars - 1) : maxChars;
        for (var i = 0; i < maxChars; i++)
        {
            var code = i < text.Length && i < textCapacity ? text[i] : '\0';
            WriteUInt16(bytes, offset + i * 2, code);
        }
    }

    public static string ToHex(byte[] bytes)
    {
        var builder = new StringBuilder(bytes.Length * 3);
        for (var i = 0; i < bytes.Length; i++)
        {
            if (i > 0)
            {
                builder.Append(i % 16 == 0 ? Environment.NewLine : ' ');
            }

            builder.Append(bytes[i].ToString("X2", CultureInfo.InvariantCulture));
        }

        return builder.ToString();
    }

    public static byte[] FromHex(string text, int expectedLength)
    {
        var hex = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (Uri.IsHexDigit(ch))
            {
                hex.Append(ch);
            }
        }

        if (hex.Length % 2 != 0)
        {
            throw new FormatException("Hex length must be even.");
        }

        var result = new byte[hex.Length / 2];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = byte.Parse(hex.ToString(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }

        if (result.Length != expectedLength)
        {
            throw new FormatException($"Expected {expectedLength} bytes, but got {result.Length} bytes.");
        }

        return result;
    }
}
