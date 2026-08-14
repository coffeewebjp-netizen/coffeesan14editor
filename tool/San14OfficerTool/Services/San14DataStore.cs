using System.Collections.ObjectModel;
using San14OfficerTool.Models;

namespace San14OfficerTool.Services;

internal sealed class San14DataStore
{
    public ObservableCollection<OfficerRecord> Records { get; } = new();

    public string? EditDataPath { get; private set; }

    public byte[]? EmptyTemplate { get; private set; }

    public void Load(string path)
    {
        LoadBytes(File.ReadAllBytes(path), path);
    }

    public void LoadBankBytes(byte[] bytes)
    {
        LoadBytes(bytes, EditDataPath);
    }

    public byte[] ToBytes()
    {
        var output = new byte[San14Constants.RecordCount * San14Constants.RecordSize];
        for (var i = 0; i < Records.Count; i++)
        {
            Buffer.BlockCopy(Records[i].RawBytes, 0, output, i * San14Constants.RecordSize, San14Constants.RecordSize);
        }

        return output;
    }

    private void LoadBytes(byte[] bytes, string? editDataPath)
    {
        if (bytes.Length != San14Constants.RecordCount * San14Constants.RecordSize)
        {
            throw new InvalidDataException(
                $"Unexpected editdataex.s14 length: {bytes.Length}. Expected {San14Constants.RecordCount * San14Constants.RecordSize}.");
        }

        EditDataPath = editDataPath;
        Records.Clear();
        EmptyTemplate = null;

        for (var i = 0; i < San14Constants.RecordCount; i++)
        {
            var recordBytes = new byte[San14Constants.RecordSize];
            Buffer.BlockCopy(bytes, i * San14Constants.RecordSize, recordBytes, 0, San14Constants.RecordSize);
            var record = new OfficerRecord(i, recordBytes);
            if (!record.IsUsed && EmptyTemplate is null)
            {
                EmptyTemplate = recordBytes.ToArray();
            }

            Records.Add(record);
        }
    }

    public void Save()
    {
        if (EditDataPath is null)
        {
            throw new InvalidOperationException("No editdataex.s14 is loaded.");
        }

        File.WriteAllBytes(EditDataPath, ToBytes());
    }

    public OfficerRecord AddFromTemplate(OfficerRecord template)
    {
        var target = Records.FirstOrDefault(x => !x.IsUsed)
            ?? throw new InvalidOperationException("No empty custom officer slots remain. The observed limit is 150 records.");

        var clone = template.CloneForIndex(target.RecordIndex);
        Records[target.RecordIndex] = clone;
        return clone;
    }

    public void Delete(OfficerRecord record)
    {
        Records[record.RecordIndex] = OfficerRecord.CreateBlank(record.RecordIndex, EmptyTemplate);
    }

    public static string? FindDefaultEditDataPath()
    {
        var steamUserdata = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            "Steam",
            "userdata");

        if (!Directory.Exists(steamUserdata))
        {
            return null;
        }

        foreach (var userDir in Directory.EnumerateDirectories(steamUserdata))
        {
            var candidate = Path.Combine(userDir, San14Constants.AppId.ToString(), "remote", "editdataex.s14");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}
