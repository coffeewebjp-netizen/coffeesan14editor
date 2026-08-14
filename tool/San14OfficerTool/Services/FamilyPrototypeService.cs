using San14OfficerTool.Models;

namespace San14OfficerTool.Services;

internal sealed record DeckTransferResult(byte[] TargetBytes, int TargetIndex, IReadOnlyList<string> Warnings);

internal static class FamilyPrototypeService
{
    public static IReadOnlyList<OfficerRecord> ParseBank(byte[] bytes)
    {
        var expected = San14Constants.RecordCount * San14Constants.RecordSize;
        if (bytes.Length != expected)
        {
            throw new InvalidDataException($"Bank length is {bytes.Length}; expected {expected} bytes.");
        }

        var records = new List<OfficerRecord>(San14Constants.RecordCount);
        for (var i = 0; i < San14Constants.RecordCount; i++)
        {
            var raw = new byte[San14Constants.RecordSize];
            Buffer.BlockCopy(bytes, i * San14Constants.RecordSize, raw, 0, raw.Length);
            records.Add(new OfficerRecord(i, raw));
        }

        return records;
    }

    public static byte[] SerializeBank(IReadOnlyList<OfficerRecord> records)
    {
        if (records.Count != San14Constants.RecordCount)
        {
            throw new InvalidDataException($"A bank must contain {San14Constants.RecordCount} records.");
        }

        var bytes = new byte[San14Constants.RecordCount * San14Constants.RecordSize];
        for (var i = 0; i < records.Count; i++)
        {
            Buffer.BlockCopy(records[i].RawBytes, 0, bytes, i * San14Constants.RecordSize, San14Constants.RecordSize);
        }

        return bytes;
    }


    public static byte[] CreateBlankBank(byte[]? emptyTemplate)
    {
        var records = Enumerable.Range(0, San14Constants.RecordCount)
            .Select(index => OfficerRecord.CreateBlank(index, emptyTemplate))
            .ToList();
        return SerializeBank(records);
    }
    public static DeckTransferResult CopyToBank(
        OfficerRecord source,
        IReadOnlyList<OfficerRecord> sourceRecords,
        byte[] targetBytes)
    {
        var targetRecords = ParseBank(targetBytes).ToList();
        var duplicate = targetRecords.FirstOrDefault(x =>
            x.IsUsed && x.DisplayName == source.DisplayName && x.BirthYear == source.BirthYear);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"{source.DisplayName} already exists in the target deck (row {duplicate.RecordIndex}).");
        }

        var empty = targetRecords.FirstOrDefault(x => !x.IsUsed)
            ?? throw new InvalidOperationException("The target deck has no empty officer slots.");
        var clone = source.CloneForIndex(empty.RecordIndex);
        var warnings = new List<string>();
        clone.FatherId = 0;
        clone.MotherId = 0;
        clone.SpouseId = 0;
        clone.SwornSiblingId = 0;
        clone.RelationId1 = 0;
        if (source.FatherId != 0 || source.MotherId != 0 || source.SpouseId != 0 || source.SwornSiblingId != 0 || source.RelationId1 != 0)
        {
            warnings.Add("Relationships were cleared intentionally. Rebuild them inside the target deck.");
        }

        targetRecords[empty.RecordIndex] = clone;
        return new DeckTransferResult(SerializeBank(targetRecords), empty.RecordIndex, warnings);
    }

    public static void RemoveIncomingRelations(IEnumerable<OfficerRecord> records, int removedId)
    {
        foreach (var record in records.Where(x => x.IsUsed))
        {
            if (record.FatherId == removedId) record.FatherId = 0;
            if (record.MotherId == removedId) record.MotherId = 0;
            if (record.SpouseId == removedId) record.SpouseId = 0;
            if (record.SwornSiblingId == removedId) record.SwornSiblingId = 0;
            if (record.RelationId1 == removedId) record.RelationId1 = 0;
        }
    }

    public static string BuildFamilySummary(OfficerRecord selected, IReadOnlyList<OfficerRecord> records)
    {
        string NameFor(int id) => id == 0
            ? "(none)"
            : records.FirstOrDefault(x => x.IsUsed && x.Id == id)?.DisplayName ?? $"unresolved ID {id}";

        var children = records
            .Where(x => x.IsUsed && (x.FatherId == selected.Id || x.MotherId == selected.Id))
            .OrderBy(x => x.BirthYear).ThenBy(x => x.RecordIndex).ToList();
        var siblings = records
            .Where(x => x.IsUsed && x.Id != selected.Id)
            .Where(x =>
                (selected.FatherId != 0 && x.FatherId == selected.FatherId) ||
                (selected.MotherId != 0 && x.MotherId == selected.MotherId))
            .OrderBy(x => x.BirthYear).ThenBy(x => x.RecordIndex).ToList();

        var lines = new List<string>
        {
            $"◆ {selected.DisplayName}  ID {selected.Id} / born {selected.BirthYear}",
            $"├─ Father: {NameFor(selected.FatherId)}",
            $"├─ Mother: {NameFor(selected.MotherId)}",
            $"├─ Spouse: {NameFor(selected.SpouseId)}",
            $"├─ Sworn: {NameFor(selected.SwornSiblingId)}",
            $"└─ Relation 1: {NameFor(selected.RelationId1)}",
            "", $"Siblings ({siblings.Count})"
        };
        lines.AddRange(siblings.Select(x => $"  ├─ {x.DisplayName}  born {x.BirthYear} / ID {x.Id}"));
        lines.Add("");
        lines.Add($"Children ({children.Count})");
        lines.AddRange(children.Select(x => $"  ├─ {x.DisplayName}  born {x.BirthYear} / ID {x.Id}"));
        return string.Join(Environment.NewLine, lines);
    }

}
