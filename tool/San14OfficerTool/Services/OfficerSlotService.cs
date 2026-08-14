using System.Collections.ObjectModel;
using San14OfficerTool.Models;

namespace San14OfficerTool.Services;

internal static class OfficerSlotService
{
    public static OfficerRecord Move(
        ObservableCollection<OfficerRecord> records,
        int sourceIndex,
        int targetIndex)
    {
        Validate(records, sourceIndex, targetIndex);
        if (!records[sourceIndex].IsUsed)
        {
            throw new InvalidOperationException("Select a used officer before moving a slot.");
        }

        if (sourceIndex == targetIndex) return records[sourceIndex];
        var original = records.Select(CloneAtSameIndex).ToList();
        var idMap = new Dictionary<int, int>();

        if (sourceIndex < targetIndex)
        {
            for (var oldIndex = sourceIndex + 1; oldIndex <= targetIndex; oldIndex++)
            {
                Place(records, original[oldIndex], oldIndex - 1, idMap);
            }
        }
        else
        {
            for (var oldIndex = sourceIndex - 1; oldIndex >= targetIndex; oldIndex--)
            {
                Place(records, original[oldIndex], oldIndex + 1, idMap);
            }
        }

        Place(records, original[sourceIndex], targetIndex, idMap);
        RemapRelations(records, idMap);
        return records[targetIndex];
    }

    public static OfficerRecord Swap(
        ObservableCollection<OfficerRecord> records,
        int firstIndex,
        int secondIndex)
    {
        Validate(records, firstIndex, secondIndex);
        if (!records[firstIndex].IsUsed)
        {
            throw new InvalidOperationException("Select a used officer before swapping slots.");
        }

        if (firstIndex == secondIndex) return records[firstIndex];
        var first = CloneAtSameIndex(records[firstIndex]);
        var second = CloneAtSameIndex(records[secondIndex]);
        var idMap = new Dictionary<int, int>();
        Place(records, second, firstIndex, idMap);
        Place(records, first, secondIndex, idMap);
        RemapRelations(records, idMap);
        return records[secondIndex];
    }

    private static void Place(
        ObservableCollection<OfficerRecord> records,
        OfficerRecord source,
        int newIndex,
        Dictionary<int, int> idMap)
    {
        var raw = source.RawBytes.ToArray();
        var placed = new OfficerRecord(newIndex, raw);
        if (source.IsUsed)
        {
            var newId = San14Constants.ExpectedOfficerId(newIndex);
            idMap[source.Id] = newId;
            placed.Id = newId;
        }
        else
        {
            placed.Id = 0;
        }

        records[newIndex] = placed;
    }

    private static OfficerRecord CloneAtSameIndex(OfficerRecord record) =>
        new(record.RecordIndex, record.RawBytes.ToArray());

    private static void RemapRelations(
        IEnumerable<OfficerRecord> records,
        IReadOnlyDictionary<int, int> idMap)
    {
        int Remap(int id) => idMap.TryGetValue(id, out var mapped) ? mapped : id;
        foreach (var record in records.Where(x => x.IsUsed))
        {
            record.FatherId = Remap(record.FatherId);
            record.MotherId = Remap(record.MotherId);
            record.SpouseId = Remap(record.SpouseId);
            record.SwornSiblingId = Remap(record.SwornSiblingId);
            record.RelationId1 = Remap(record.RelationId1);
        }
    }

    private static void Validate(
        IReadOnlyCollection<OfficerRecord> records,
        int firstIndex,
        int secondIndex)
    {
        if (records.Count != San14Constants.RecordCount)
        {
            throw new InvalidOperationException($"Expected {San14Constants.RecordCount} deck slots.");
        }

        if (firstIndex < 0 || firstIndex >= records.Count || secondIndex < 0 || secondIndex >= records.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(secondIndex), "The target slot is outside this deck.");
        }
    }
}
