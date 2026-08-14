using System.IO.Compression;

namespace San14OfficerTool.Services;

internal static class ZpDecoder
{
    private const int DataOffset = 0x800;
    private const int BlockAlignment = 0x80;

    public static byte[] Decompress(byte[] bytes)
    {
        if (bytes.Length < DataOffset || bytes[0] != (byte)'z' || bytes[1] != (byte)'p' || bytes[2] != (byte)'1')
        {
            throw new InvalidDataException("Not a zp1 file.");
        }

        var decompressedSize = BitConverter.ToInt32(bytes, 0x04);
        var blockCount = BitConverter.ToInt32(bytes, 0x0C);
        var sizes = new int[blockCount];
        for (var i = 0; i < blockCount; i++)
        {
            sizes[i] = BitConverter.ToInt32(bytes, 0x10 + i * 4);
        }

        using var output = new MemoryStream(decompressedSize);
        var offset = DataOffset;
        foreach (var storedBlockSize in sizes)
        {
            var compressedLength = BitConverter.ToInt32(bytes, offset);
            using var compressed = new MemoryStream(bytes, offset + 4, compressedLength);
            using var zlib = new ZLibStream(compressed, CompressionMode.Decompress, leaveOpen: false);
            zlib.CopyTo(output);
            offset += Align(storedBlockSize, BlockAlignment);
        }

        var result = output.ToArray();
        if (result.Length != decompressedSize)
        {
            throw new InvalidDataException($"Unexpected zp1 output size {result.Length}; expected {decompressedSize}.");
        }

        return result;
    }

    private static int Align(int value, int alignment)
    {
        return ((value + alignment - 1) / alignment) * alignment;
    }
}

