using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using San14OfficerTool.Models;

if (args.Length >= 3 && args[0] == "--pe-strings")
{
    var modulePath = Path.GetFullPath(args[1]);
    var resourceOutputPath = Path.GetFullPath(args[2]);
    var module = NativeMethods.LoadLibraryEx(modulePath, IntPtr.Zero, NativeMethods.LoadLibraryAsDataFile | NativeMethods.LoadLibraryAsImageResource);
    if (module == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    try
    {
        var lines = new List<string>();
        var buffer = new StringBuilder(8192);
        for (uint id = 1; id <= ushort.MaxValue; id++)
        {
            buffer.Clear();
            var length = NativeMethods.LoadString(module, id, buffer, buffer.Capacity);
            if (length > 0) lines.Add($"{id}\t{buffer}");
        }
        File.WriteAllLines(resourceOutputPath, lines, new UTF8Encoding(false));
        Console.WriteLine($"Extracted {lines.Count} string resources to {resourceOutputPath}");
    }
    finally
    {
        NativeMethods.FreeLibrary(module);
    }
    return 0;
}

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: San14OfficerTool.DataProbe <zp1-file> <output-file> [search terms ...]");
    return 2;
}

var inputPath = Path.GetFullPath(args[0]);
var outputPath = Path.GetFullPath(args[1]);
var assembly = typeof(OfficerRecord).Assembly;
var decoderType = assembly.GetType("San14OfficerTool.Services.ZpDecoder", throwOnError: true)!;
var decompress = decoderType.GetMethod("Decompress", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
var decoded = (byte[])decompress.Invoke(null, [File.ReadAllBytes(inputPath)])!;
File.WriteAllBytes(outputPath, decoded);

Console.WriteLine($"Decoded {inputPath}");
Console.WriteLine($"Output: {outputPath} ({decoded.Length} bytes)");
Console.WriteLine($"First 32: {Convert.ToHexString(decoded.AsSpan(0, Math.Min(32, decoded.Length)))}");

foreach (var term in args.Skip(2))
{
    var utf16Index = Encoding.Unicode.GetString(decoded).IndexOf(term, StringComparison.Ordinal);
    var utf8Index = Encoding.UTF8.GetString(decoded).IndexOf(term, StringComparison.Ordinal);
    Console.WriteLine($"{term}: UTF16 char={utf16Index}, byte~0x{(utf16Index < 0 ? -1 : utf16Index * 2):X}; UTF8 char={utf8Index}");
}

return 0;

internal static class NativeMethods
{
    public const uint LoadLibraryAsDataFile = 0x00000002;
    public const uint LoadLibraryAsImageResource = 0x00000020;

    [DllImport("kernel32.dll", EntryPoint = "LoadLibraryExW", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr LoadLibraryEx(string fileName, IntPtr file, uint flags);

    [DllImport("user32.dll", EntryPoint = "LoadStringW", CharSet = CharSet.Unicode)]
    public static extern int LoadString(IntPtr instance, uint id, StringBuilder buffer, int bufferMax);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool FreeLibrary(IntPtr module);
}
