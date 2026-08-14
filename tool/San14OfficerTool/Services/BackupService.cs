namespace San14OfficerTool.Services;

internal sealed class BackupService
{
    public string BackupRoot { get; }

    public BackupService()
    {
        BackupRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "KoeiTecmo",
            "SAN14",
            "San14OfficerTool_Backups");
    }

    public string CreateBackup(IEnumerable<string?> originalPaths, string reason)
    {
        Directory.CreateDirectory(BackupRoot);
        var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var backupDir = Path.Combine(BackupRoot, $"{stamp}_{Sanitize(reason)}");
        Directory.CreateDirectory(backupDir);

        var manifestLines = new List<string>();
        foreach (var originalPath in originalPaths.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct())
        {
            if (originalPath is null || !File.Exists(originalPath))
            {
                continue;
            }

            var name = Path.GetFileName(originalPath);
            var backupPath = Path.Combine(backupDir, name);
            File.Copy(originalPath, backupPath, overwrite: true);
            manifestLines.Add($"{backupPath}\t{originalPath}");
        }

        File.WriteAllLines(Path.Combine(backupDir, "manifest.tsv"), manifestLines);
        return backupDir;
    }

    public IReadOnlyList<string> ListBackups()
    {
        if (!Directory.Exists(BackupRoot))
        {
            return Array.Empty<string>();
        }

        return Directory.EnumerateDirectories(BackupRoot)
            .OrderByDescending(x => x)
            .ToList();
    }

    public void Restore(string backupDir)
    {
        var manifest = Path.Combine(backupDir, "manifest.tsv");
        if (!File.Exists(manifest))
        {
            throw new FileNotFoundException("Backup manifest not found.", manifest);
        }

        foreach (var line in File.ReadLines(manifest))
        {
            var parts = line.Split('\t');
            if (parts.Length != 2)
            {
                continue;
            }

            var backupPath = parts[0];
            var originalPath = parts[1];
            if (File.Exists(backupPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(originalPath)!);
                File.Copy(backupPath, originalPath, overwrite: true);
            }
        }
    }

    private static string Sanitize(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(value.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
    }
}
