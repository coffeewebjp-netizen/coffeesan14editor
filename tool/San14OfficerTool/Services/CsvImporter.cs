using System.Globalization;
using System.Text;
using San14OfficerTool.Models;

namespace San14OfficerTool.Services;

internal static class CsvImporter
{
    public static IReadOnlyList<Dictionary<string, string>> ReadRows(string path)
    {
        var lines = File.ReadAllLines(path, Encoding.UTF8)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();

        if (lines.Count == 0)
        {
            return Array.Empty<Dictionary<string, string>>();
        }

        var headers = SplitCsvLine(lines[0]).Select(Normalize).ToList();
        var rows = new List<Dictionary<string, string>>();
        foreach (var line in lines.Skip(1))
        {
            var values = SplitCsvLine(line);
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < headers.Count && i < values.Count; i++)
            {
                row[headers[i]] = values[i];
            }

            rows.Add(row);
        }

        return rows;
    }

    public static void ApplyRow(OfficerRecord record, Dictionary<string, string> row)
    {
        record.FamilyName = Get(row, "familyname", "family", "sei", "姓") ?? record.FamilyName;
        record.GivenName = Get(row, "givenname", "given", "mei", "名") ?? record.GivenName;
        record.ExtraName = Get(row, "extraname", "azana", "字") ?? record.ExtraName;

        var yomi = Get(row, "yomi", "reading", "読み");
        if (!string.IsNullOrWhiteSpace(yomi))
        {
            record.Reading1 = TakeText(yomi, 0, San14Constants.ReadingTextChars);
            record.Reading2 = TakeText(yomi, San14Constants.ReadingTextChars, San14Constants.ReadingTextChars);
        }
        else
        {
            record.Reading1 = Get(row, "reading1", "yomi1", "読み1") ?? record.Reading1;
            record.Reading2 = Get(row, "reading2", "yomi2", "読み2") ?? record.Reading2;
            record.Reading3 = Get(row, "reading3", "yomi3", "読み3") ?? record.Reading3;
        }

        ApplyInt(row, value => record.FaceId = value, "faceid", "顔id");
        ApplyInt(row, value => record.AddFaceSlot = value, "faceslot", "addfaceslot", "face", "kao", "顔slot", "顔スロット");
        ApplyInt(row, value => record.AddFaceSlot = value > 0 ? value - 1 : throw new InvalidOperationException("FaceNo must be 1 or greater."), "faceno", "officialfaceno", "cgno", "cgtoolno", "kaono");

        ApplyByte(row, value => record.GenderCode = value, "gendercode", "gender", "sex", "性別");
        ApplyResolvedByte(row, value => record.GenderCode = value, San14Lookup.TryResolveGender, "gendertext", "gendername", "gender", "sex", "性別");
        ApplyByte(row, value => record.BirthYear = value, "birthyear", "birth", "生年");
        ApplyInt(row, value => record.DeathYear = value, "deathyear", "death", "没年");

        ApplyInt(row, value => record.FatherId = value, "fatherid", "father", "父親");
        ApplyInt(row, value => record.MotherId = value, "motherid", "mother", "母親");
        ApplyInt(row, value => record.SpouseId = value, "spouseid", "spouse", "配偶者");
        ApplyInt(row, value => record.SwornSiblingId = value, "swornsiblingid", "sworn", "義兄弟");
        ApplyInt(row, value => record.RelationId1 = value, "relationid1", "relation1", "親愛武将", "嫌悪武将", "関係1");

        ApplyByte(row, value => record.Leadership = value, "leadership", "lead", "tou", "統率");
        ApplyByte(row, value => record.War = value, "war", "bu", "武力");
        ApplyByte(row, value => record.Intelligence = value, "intelligence", "int", "chi", "知力");
        ApplyByte(row, value => record.Politics = value, "politics", "pol", "seiji", "政治");
        ApplyByte(row, value => record.Charm = value, "charm", "cha", "魅力");

        ApplyInt(row, value => record.Trait1 = value, "trait1", "individuality1", "個性1");
        ApplyInt(row, value => record.Trait2 = value, "trait2", "individuality2", "個性2");
        ApplyInt(row, value => record.Trait3 = value, "trait3", "individuality3", "個性3");
        ApplyInt(row, value => record.Trait4 = value, "trait4", "individuality4", "個性4");
        ApplyInt(row, value => record.Trait5 = value, "trait5", "individuality5", "個性5");
        ApplyResolvedInt(row, value => record.Trait1 = value, San14Lookup.TryResolveTrait, "trait1", "individuality1", "個性1");
        ApplyResolvedInt(row, value => record.Trait2 = value, San14Lookup.TryResolveTrait, "trait2", "individuality2", "個性2");
        ApplyResolvedInt(row, value => record.Trait3 = value, San14Lookup.TryResolveTrait, "trait3", "individuality3", "個性3");
        ApplyResolvedInt(row, value => record.Trait4 = value, San14Lookup.TryResolveTrait, "trait4", "individuality4", "個性4");
        ApplyResolvedInt(row, value => record.Trait5 = value, San14Lookup.TryResolveTrait, "trait5", "individuality5", "個性5");
        ApplyResolvedList(row, values => SetTraits(record, values), San14Lookup.TryResolveTrait, "traits", "traitstext", "individualities", "個性", "個性一覧");

        ApplyInt(row, value => record.FormationMask = value, "formationmask", "formation", "陣形");
        ApplyResolvedInt(row, value => record.FormationMask = value, San14Lookup.TryResolveFormationMask, "formationmask", "formation", "formationtext", "陣形");

        ApplyByte(row, value => record.Tactic1 = value, "tactic1", "strategy1", "戦法1");
        ApplyByte(row, value => record.Tactic2 = value, "tactic2", "strategy2", "戦法2");
        ApplyByte(row, value => record.Tactic3 = value, "tactic3", "strategy3", "戦法3");
        ApplyByte(row, value => record.Tactic4 = value, "tactic4", "strategy4", "戦法4");
        ApplyByte(row, value => record.Tactic5 = value, "tactic5", "strategy5", "戦法5");
        ApplyByte(row, value => record.Tactic6 = value, "tactic6", "strategy6", "戦法6");
        ApplyByte(row, value => record.Tactic7 = value, "tactic7", "strategy7", "戦法7");
        ApplyByte(row, value => record.Tactic8 = value, "tactic8", "strategy8", "戦法8");
        ApplyByte(row, value => record.Tactic9 = value, "tactic9", "strategy9", "戦法9");
        ApplyByte(row, value => record.Tactic10 = value, "tactic10", "strategy10", "戦法10");
        ApplyResolvedByte(row, value => record.Tactic1 = value, San14Lookup.TryResolveTactic, "tactic1", "strategy1", "戦法1");
        ApplyResolvedByte(row, value => record.Tactic2 = value, San14Lookup.TryResolveTactic, "tactic2", "strategy2", "戦法2");
        ApplyResolvedByte(row, value => record.Tactic3 = value, San14Lookup.TryResolveTactic, "tactic3", "strategy3", "戦法3");
        ApplyResolvedByte(row, value => record.Tactic4 = value, San14Lookup.TryResolveTactic, "tactic4", "strategy4", "戦法4");
        ApplyResolvedByte(row, value => record.Tactic5 = value, San14Lookup.TryResolveTactic, "tactic5", "strategy5", "戦法5");
        ApplyResolvedByte(row, value => record.Tactic6 = value, San14Lookup.TryResolveTactic, "tactic6", "strategy6", "戦法6");
        ApplyResolvedByte(row, value => record.Tactic7 = value, San14Lookup.TryResolveTactic, "tactic7", "strategy7", "戦法7");
        ApplyResolvedByte(row, value => record.Tactic8 = value, San14Lookup.TryResolveTactic, "tactic8", "strategy8", "戦法8");
        ApplyResolvedByte(row, value => record.Tactic9 = value, San14Lookup.TryResolveTactic, "tactic9", "strategy9", "戦法9");
        ApplyResolvedByte(row, value => record.Tactic10 = value, San14Lookup.TryResolveTactic, "tactic10", "strategy10", "戦法10");
        ApplyResolvedList(row, values => SetTactics(record, values), San14Lookup.TryResolveTactic, "tactics", "tacticstext", "strategies", "戦法", "戦法一覧");

        ApplyByte(row, value => record.DoctrineCode = value, "doctrinecode", "doctrine", "主義");
        ApplyResolvedByte(row, value => record.DoctrineCode = value, San14Lookup.TryResolveDoctrine, "doctrinecode", "doctrine", "doctrinetext", "主義");
        ApplyByte(row, value => record.PolicyId = value, "policyid", "policy", "政策");
        ApplyResolvedByte(row, value => record.PolicyId = value, San14Lookup.TryResolvePolicy, "policyid", "policy", "policytext", "政策");
        ApplyByte(row, value => record.PolicyLevel = value, "policylevel", "policylv", "政策lv");
        ApplyByte(row, value => record.VoiceTone = value, "voicetone", "voice", "tone", "声", "口調");
        ApplyResolvedByte(row, value => record.VoiceTone = value, San14Lookup.TryResolveVoiceTone, "voicetone", "voicetext", "voice", "tone", "声", "口調");

        var biography = Get(row, "biography", "bio", "legend", "列伝");
        if (!string.IsNullOrWhiteSpace(biography))
        {
            record.Biography = biography;
        }
    }

    public static void ResolveRelationNames(
        IEnumerable<OfficerRecord> allRecords,
        IEnumerable<(OfficerRecord Record, Dictionary<string, string> Row)> rows)
    {
        var records = allRecords.Where(x => x.IsUsed).ToList();
        foreach (var (record, row) in rows)
        {
            ApplyRelation(row, records, value => record.FatherId = value, "fathername", "fatherdisplay", "father", "父親名", "父親", "父");
            ApplyRelation(row, records, value => record.MotherId = value, "mothername", "motherdisplay", "mother", "母親名", "母親", "母");
            ApplyRelation(row, records, value => record.SpouseId = value, "spousename", "spousedisplay", "spouse", "配偶者名", "配偶者");
            ApplyRelation(row, records, value => record.SwornSiblingId = value, "swornsiblingname", "swornname", "sworn", "義兄弟名", "義兄弟");
            ApplyRelation(row, records, value => record.RelationId1 = value, "relation1name", "relationname", "relation1", "親愛武将", "嫌悪武将", "関係1");
        }
    }

    public static int? GetRecordIndex(Dictionary<string, string> row)
    {
        return TryInt(Get(row, "recordindex", "index", "row", "#"), out var index) ? index : null;
    }

    public static int? GetOfficerId(Dictionary<string, string> row)
    {
        return TryInt(Get(row, "id", "officerid", "武将id"), out var id) ? id : null;
    }
    public static int? GetTemplateIndex(Dictionary<string, string> row)
    {
        return TryInt(Get(row, "templateindex", "template", "sourceindex", "テンプレート"), out var index) ? index : null;
    }

    public static string CreateTemplateCsv(OfficerRecord? template, IEnumerable<OfficerRecord> records)
    {
        var list = records.ToList();
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(",", TemplateHeaders));
        if (template is null)
        {
            return builder.ToString();
        }

        var values = new[]
        {
            template.RecordIndex.ToString(CultureInfo.InvariantCulture),
            template.FamilyName,
            template.GivenName,
            template.ExtraName,
            template.NameReading,
            template.AddFaceSlot?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            template.OfficialFaceNo?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            template.GenderText,
            template.BirthYear.ToString(CultureInfo.InvariantCulture),
            template.DeathYear.ToString(CultureInfo.InvariantCulture),
            template.FatherId.ToString(CultureInfo.InvariantCulture),
            NameFor(list, template.FatherId),
            template.MotherId.ToString(CultureInfo.InvariantCulture),
            NameFor(list, template.MotherId),
            template.SpouseId.ToString(CultureInfo.InvariantCulture),
            NameFor(list, template.SpouseId),
            template.SwornSiblingId.ToString(CultureInfo.InvariantCulture),
            NameFor(list, template.SwornSiblingId),
            template.RelationId1.ToString(CultureInfo.InvariantCulture),
            NameFor(list, template.RelationId1),
            template.Leadership.ToString(CultureInfo.InvariantCulture),
            template.War.ToString(CultureInfo.InvariantCulture),
            template.Intelligence.ToString(CultureInfo.InvariantCulture),
            template.Politics.ToString(CultureInfo.InvariantCulture),
            template.Charm.ToString(CultureInfo.InvariantCulture),
            template.Trait1.ToString(CultureInfo.InvariantCulture),
            template.Trait2.ToString(CultureInfo.InvariantCulture),
            template.Trait3.ToString(CultureInfo.InvariantCulture),
            template.Trait4.ToString(CultureInfo.InvariantCulture),
            template.Trait5.ToString(CultureInfo.InvariantCulture),
            template.TraitsText,
            template.FormationMask.ToString(CultureInfo.InvariantCulture),
            template.FormationText,
            template.Tactic1.ToString(CultureInfo.InvariantCulture),
            template.Tactic2.ToString(CultureInfo.InvariantCulture),
            template.Tactic3.ToString(CultureInfo.InvariantCulture),
            template.Tactic4.ToString(CultureInfo.InvariantCulture),
            template.Tactic5.ToString(CultureInfo.InvariantCulture),
            template.Tactic6.ToString(CultureInfo.InvariantCulture),
            template.Tactic7.ToString(CultureInfo.InvariantCulture),
            template.Tactic8.ToString(CultureInfo.InvariantCulture),
            template.Tactic9.ToString(CultureInfo.InvariantCulture),
            template.Tactic10.ToString(CultureInfo.InvariantCulture),
            template.TacticsText,
            template.DoctrineCode.ToString(CultureInfo.InvariantCulture),
            template.DoctrineText,
            template.PolicyId.ToString(CultureInfo.InvariantCulture),
            template.PolicyText,
            template.PolicyLevel.ToString(CultureInfo.InvariantCulture),
            template.VoiceTone.ToString(CultureInfo.InvariantCulture),
            template.VoiceToneText,
            template.Biography
        };
        builder.AppendLine(string.Join(",", values.Select(Escape)));
        return builder.ToString();
    }
    public static string ToCsv(IEnumerable<OfficerRecord> records)
    {
        var list = records.ToList();
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(",", Headers));
        foreach (var record in list)
        {
            var values = new[]
            {
                record.RecordIndex.ToString(CultureInfo.InvariantCulture),
                record.IsUsed.ToString(),
                record.Id.ToString(CultureInfo.InvariantCulture),
                record.FamilyName,
                record.GivenName,
                record.ExtraName,
                record.Reading1,
                record.Reading2,
                record.Reading3,
                record.FaceId.ToString(CultureInfo.InvariantCulture),
                record.AddFaceSlot?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                record.OfficialFaceNo?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                record.GenderCode.ToString(CultureInfo.InvariantCulture),
                record.GenderText,
                record.BirthYear.ToString(CultureInfo.InvariantCulture),
                record.DeathYear.ToString(CultureInfo.InvariantCulture),
                record.LifeSpan.ToString(CultureInfo.InvariantCulture),
                record.FatherId.ToString(CultureInfo.InvariantCulture),
                NameFor(list, record.FatherId),
                record.MotherId.ToString(CultureInfo.InvariantCulture),
                NameFor(list, record.MotherId),
                record.SpouseId.ToString(CultureInfo.InvariantCulture),
                NameFor(list, record.SpouseId),
                record.SwornSiblingId.ToString(CultureInfo.InvariantCulture),
                NameFor(list, record.SwornSiblingId),
                record.RelationId1.ToString(CultureInfo.InvariantCulture),
                NameFor(list, record.RelationId1),
                record.Leadership.ToString(CultureInfo.InvariantCulture),
                record.War.ToString(CultureInfo.InvariantCulture),
                record.Intelligence.ToString(CultureInfo.InvariantCulture),
                record.Politics.ToString(CultureInfo.InvariantCulture),
                record.Charm.ToString(CultureInfo.InvariantCulture),
                record.Trait1.ToString(CultureInfo.InvariantCulture),
                record.Trait2.ToString(CultureInfo.InvariantCulture),
                record.Trait3.ToString(CultureInfo.InvariantCulture),
                record.Trait4.ToString(CultureInfo.InvariantCulture),
                record.Trait5.ToString(CultureInfo.InvariantCulture),
                record.TraitsText,
                record.FormationMask.ToString(CultureInfo.InvariantCulture),
                record.FormationText,
                record.Tactic1.ToString(CultureInfo.InvariantCulture),
                record.Tactic2.ToString(CultureInfo.InvariantCulture),
                record.Tactic3.ToString(CultureInfo.InvariantCulture),
                record.Tactic4.ToString(CultureInfo.InvariantCulture),
                record.Tactic5.ToString(CultureInfo.InvariantCulture),
                record.Tactic6.ToString(CultureInfo.InvariantCulture),
                record.Tactic7.ToString(CultureInfo.InvariantCulture),
                record.Tactic8.ToString(CultureInfo.InvariantCulture),
                record.Tactic9.ToString(CultureInfo.InvariantCulture),
                record.Tactic10.ToString(CultureInfo.InvariantCulture),
                record.TacticsText,
                record.DoctrineCode.ToString(CultureInfo.InvariantCulture),
                record.DoctrineText,
                record.PolicyId.ToString(CultureInfo.InvariantCulture),
                record.PolicyText,
                record.PolicyLevel.ToString(CultureInfo.InvariantCulture),
                record.VoiceTone.ToString(CultureInfo.InvariantCulture),
                record.VoiceToneText,
                record.Biography
            };
            builder.AppendLine(string.Join(",", values.Select(Escape)));
        }

        return builder.ToString();
    }

    private static readonly string[] TemplateHeaders =
    {
        "TemplateIndex", "FamilyName", "GivenName", "ExtraName", "Yomi", "FaceSlot", "FaceNo", "GenderText", "BirthYear", "DeathYear",
        "FatherId", "FatherName", "MotherId", "MotherName", "SpouseId", "SpouseName", "SwornSiblingId", "SwornSiblingName", "RelationId1", "Relation1Name",
        "Leadership", "War", "Intelligence", "Politics", "Charm",
        "Trait1", "Trait2", "Trait3", "Trait4", "Trait5", "TraitsText",
        "FormationMask", "FormationText",
        "Tactic1", "Tactic2", "Tactic3", "Tactic4", "Tactic5", "Tactic6", "Tactic7", "Tactic8", "Tactic9", "Tactic10", "TacticsText",
        "DoctrineCode", "DoctrineText", "PolicyId", "PolicyText", "PolicyLevel", "VoiceTone", "VoiceToneText", "Biography"
    };
    private static readonly string[] Headers =
    {
        "RecordIndex", "IsUsed", "Id", "FamilyName", "GivenName", "ExtraName", "Reading1", "Reading2", "Reading3",
        "FaceId", "FaceSlot", "FaceNo", "GenderCode", "GenderText", "BirthYear", "DeathYear", "LifeSpan",
        "FatherId", "FatherName", "MotherId", "MotherName", "SpouseId", "SpouseName", "SwornSiblingId", "SwornSiblingName", "RelationId1", "Relation1Name",
        "Leadership", "War", "Intelligence", "Politics", "Charm",
        "Trait1", "Trait2", "Trait3", "Trait4", "Trait5", "TraitsText",
        "FormationMask", "FormationText",
        "Tactic1", "Tactic2", "Tactic3", "Tactic4", "Tactic5", "Tactic6", "Tactic7", "Tactic8", "Tactic9", "Tactic10", "TacticsText",
        "DoctrineCode", "DoctrineText", "PolicyId", "PolicyText", "PolicyLevel", "VoiceTone", "VoiceToneText", "Biography"
    };

    private static void ApplyInt(Dictionary<string, string> row, Action<int> setter, params string[] keys)
    {
        if (TryInt(Get(row, keys), out var value))
        {
            setter(value);
        }
    }

    private static void ApplyByte(Dictionary<string, string> row, Action<byte> setter, params string[] keys)
    {
        if (TryByte(Get(row, keys), out var value))
        {
            setter(value);
        }
    }

    private static void ApplyResolvedInt(Dictionary<string, string> row, Action<int> setter, TryResolve resolver, params string[] keys)
    {
        var raw = Get(row, keys);
        if (raw is not null && resolver(raw, out var value))
        {
            setter(value);
        }
    }

    private static void ApplyResolvedByte(Dictionary<string, string> row, Action<byte> setter, TryResolve resolver, params string[] keys)
    {
        var raw = Get(row, keys);
        if (raw is not null && resolver(raw, out var value) && value >= 0 && value <= byte.MaxValue)
        {
            setter((byte)value);
        }
    }

    private static void ApplyResolvedList(Dictionary<string, string> row, Action<IReadOnlyList<int>> setter, TryResolve resolver, params string[] keys)
    {
        var raw = Get(row, keys);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        var values = new List<int>();
        foreach (var part in San14Lookup.SplitLookupValues(raw))
        {
            if (resolver(part, out var value))
            {
                values.Add(value);
            }
        }

        if (values.Count > 0)
        {
            setter(values);
        }
    }

    private static void ApplyRelation(Dictionary<string, string> row, IReadOnlyList<OfficerRecord> records, Action<int> setter, params string[] keys)
    {
        var raw = Get(row, keys);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        if (TryInt(raw, out var id))
        {
            setter(id);
            return;
        }

        var matches = records
            .Where(x => NameMatches(x, raw))
            .ToList();

        if (matches.Count == 1)
        {
            setter(matches[0].Id);
            return;
        }

        if (matches.Count > 1)
        {
            throw new InvalidOperationException($"Relation name '{raw}' matched multiple officers. Use the numeric Id instead.");
        }

        throw new InvalidOperationException($"Relation name '{raw}' was not found. Add the referenced officer in the same CSV, load it first, or use a numeric Id.");
    }

    private static bool NameMatches(OfficerRecord record, string value)
    {
        var normalized = NormalizeName(value);
        return NormalizeName(record.DisplayName) == normalized
            || NormalizeName(record.Reading) == normalized
            || NormalizeName(record.FamilyName) == normalized
            || NormalizeName(record.GivenName) == normalized;
    }

    private static string NameFor(IEnumerable<OfficerRecord> records, int id)
    {
        if (id == 0)
        {
            return string.Empty;
        }

        return records.FirstOrDefault(x => x.Id == id)?.DisplayName ?? string.Empty;
    }

    private static void SetTraits(OfficerRecord record, IReadOnlyList<int> values)
    {
        record.Trait1 = values.ElementAtOrDefault(0);
        record.Trait2 = values.ElementAtOrDefault(1);
        record.Trait3 = values.ElementAtOrDefault(2);
        record.Trait4 = values.ElementAtOrDefault(3);
        record.Trait5 = values.ElementAtOrDefault(4);
    }

    private static void SetTactics(OfficerRecord record, IReadOnlyList<int> values)
    {
        record.Tactic1 = ToByte(values.ElementAtOrDefault(0));
        record.Tactic2 = ToByte(values.ElementAtOrDefault(1));
        record.Tactic3 = ToByte(values.ElementAtOrDefault(2));
        record.Tactic4 = ToByte(values.ElementAtOrDefault(3));
        record.Tactic5 = ToByte(values.ElementAtOrDefault(4));
        record.Tactic6 = ToByte(values.ElementAtOrDefault(5));
        record.Tactic7 = ToByte(values.ElementAtOrDefault(6));
        record.Tactic8 = ToByte(values.ElementAtOrDefault(7));
        record.Tactic9 = ToByte(values.ElementAtOrDefault(8));
        record.Tactic10 = ToByte(values.ElementAtOrDefault(9));
    }

    private static byte ToByte(int value) => value < 0 || value > byte.MaxValue ? (byte)0 : (byte)value;

    private static string? Get(Dictionary<string, string> row, params string[] keys)
    {
        foreach (var key in keys.Select(Normalize))
        {
            if (row.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private static bool TryInt(string? value, out int result)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        value = value.Trim();
        if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return int.TryParse(value[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out result);
        }

        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
    }

    private static bool TryByte(string? value, out byte result)
    {
        result = 0;
        if (!TryInt(value, out var parsed) || parsed < 0 || parsed > 255)
        {
            return false;
        }

        result = (byte)parsed;
        return true;
    }

    private static string Normalize(string value)
    {
        return value.Trim().Replace(" ", string.Empty).Replace("_", string.Empty).ToLowerInvariant();
    }

    private static string NormalizeName(string value)
    {
        return Normalize(value).Replace("　", string.Empty, StringComparison.Ordinal);
    }

    private static string TakeText(string value, int start, int count)
    {
        if (start >= value.Length)
        {
            return string.Empty;
        }

        return value.Substring(start, Math.Min(count, value.Length - start));
    }

    private static List<string> SplitCsvLine(string line)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (ch == ',' && !inQuotes)
            {
                result.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }

        result.Add(current.ToString());
        return result;
    }

    private static string Escape(string value)
    {
        return value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r')
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
    }

    private delegate bool TryResolve(string value, out int result);
}