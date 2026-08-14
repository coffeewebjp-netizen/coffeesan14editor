using System.Text;

namespace San14OfficerTool.Services;

internal sealed class BankService
{
    public const string BankExtension = ".s14bank";
    public const string OriginalDeckName = "Deck 1 - Original";

    public string BankRoot { get; }

    public BankService()
    {
        BankRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "KoeiTecmo",
            "SAN14",
            "San14OfficerTool_Banks");
    }

    public IReadOnlyList<OfficerBankInfo> ListBanks()
    {
        if (!Directory.Exists(BankRoot))
        {
            return Array.Empty<OfficerBankInfo>();
        }

        return Directory.EnumerateFiles(BankRoot, "*" + BankExtension)
            .Select(path => new OfficerBankInfo(
                path,
                Path.GetFileNameWithoutExtension(path),
                new FileInfo(path).Length,
                File.GetLastWriteTime(path)))
            .OrderBy(x => string.Equals(x.Name, OriginalDeckName, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenByDescending(x => x.UpdatedAt)
            .ToList();
    }

    public string SaveBank(string requestedName, byte[] bytes, bool overwrite = true)
    {
        ValidateBankBytes(bytes);
        Directory.CreateDirectory(BankRoot);

        var path = GetBankPath(requestedName);
        if (!overwrite && File.Exists(path))
        {
            throw new IOException($"Bank already exists: {path}");
        }

        File.WriteAllBytes(path, bytes);
        WriteMetadata(path, bytes);
        return path;
    }

    public string GetBankPath(string requestedName)
    {
        var name = SanitizeBankName(requestedName);
        if (string.IsNullOrWhiteSpace(name))
        {
            name = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        }

        return Path.Combine(BankRoot, name + BankExtension);
    }
    public byte[] LoadBank(OfficerBankInfo bank) => LoadBank(bank.Path);

    public byte[] LoadBank(string path)
    {
        var bytes = File.ReadAllBytes(path);
        ValidateBankBytes(bytes);
        return bytes;
    }

    public static string DefaultBankName(int usedCount)
    {
        return $"bank_{DateTime.Now:yyyyMMdd_HHmmss}_{usedCount:D3}used";
    }

    private static void ValidateBankBytes(byte[] bytes)
    {
        var expected = San14Constants.RecordCount * San14Constants.RecordSize;
        if (bytes.Length != expected)
        {
            throw new InvalidDataException($"Bank file length is {bytes.Length}. Expected {expected} bytes ({San14Constants.RecordCount} records).");
        }
    }

    private static string SanitizeBankName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = new string(value.Trim().Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
        while (sanitized.Contains("__", StringComparison.Ordinal))
        {
            sanitized = sanitized.Replace("__", "_");
        }

        return sanitized.Trim(' ', '.', '_');
    }

    private static void WriteMetadata(string bankPath, byte[] bytes)
    {
        var usedCount = 0;
        for (var i = 0; i < San14Constants.RecordCount; i++)
        {
            var offset = i * San14Constants.RecordSize;
            var id = BitConverter.ToUInt16(bytes, offset + San14Constants.IdOffset);
            if (id != 0)
            {
                usedCount++;
            }
        }

        var metadataPath = Path.ChangeExtension(bankPath, ".json");
        var text = new StringBuilder()
            .AppendLine("{")
            .AppendLine($"  \"name\": \"{EscapeJson(Path.GetFileNameWithoutExtension(bankPath))}\",")
            .AppendLine($"  \"createdAt\": \"{DateTime.Now:O}\",")
            .AppendLine($"  \"recordCount\": {San14Constants.RecordCount},")
            .AppendLine($"  \"recordSize\": {San14Constants.RecordSize},")
            .AppendLine($"  \"usedCount\": {usedCount}")
            .AppendLine("}")
            .ToString();
        File.WriteAllText(metadataPath, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static string EscapeJson(string value)
    {
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}

internal sealed record OfficerBankInfo(string Path, string Name, long Length, DateTime UpdatedAt)
{
    public string Display => $"{Name}  ({UpdatedAt:yyyy-MM-dd HH:mm})";

    public override string ToString() => Display;
}