using System.Globalization;

namespace San14OfficerTool.Services;

internal static class San14Lookup
{
    private static readonly Dictionary<string, Dictionary<int, string>> Overrides = new(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<int, string> Genders = new()
    {
        [0] = "\u7537",
        [1] = "\u5973"
    };

    private static readonly Dictionary<int, string> Doctrines = San14BuiltinLookup.Doctrines();
    private static readonly Dictionary<int, string> Traits = San14BuiltinLookup.Traits();
    private static readonly Dictionary<int, string> Tactics = San14BuiltinLookup.Tactics();
    private static readonly Dictionary<int, string> Policies = San14BuiltinLookup.Policies();

    private static readonly Dictionary<int, string> VoiceTones = new()
    {
        [2] = "Voice 2", [3] = "Voice 3", [4] = "Voice 4", [5] = "Voice 5",
        [6] = "Voice 6", [7] = "Voice 7", [8] = "Voice 8", [9] = "Voice 9",
        [10] = "Voice 10", [11] = "Voice 11", [12] = "Voice 12", [13] = "Voice 13"
    };

    private static readonly Dictionary<int, string> FormationBits = new()
    {
        [0x0002] = "魚鱗", [0x0004] = "鋒矢", [0x0008] = "雁行",
        [0x0010] = "方円", [0x0020] = "鶴翼", [0x0040] = "長蛇",
        [0x0080] = "錐行", [0x0100] = "井闌", [0x0200] = "衝車",
        [0x0400] = "投石",
        [0x0800] = "走舸", [0x1000] = "蒙衝", [0x2000] = "楼船",
        [0x4000] = "輸送", [0x8000] = "輸船"
    };

    static San14Lookup()
    {
        LoadDefaultOverrides();
        LoadDefaultCustomPersonalities();
    }

    public static string GenderName(int value) => NameOrId("gender", Genders, value);
    public static string DoctrineName(int value) => NameOrId("doctrine", Doctrines, value);
    public static string VoiceToneName(int value) => NameOrId("voice", VoiceTones, value);
    public static string TraitName(int value) => NameOrId("trait", Traits, value);
    public static string TacticName(int value) => NameOrId("tactic", Tactics, value);
    public static string PolicyName(int value) => NameOrId("policy", Policies, value);

    public static IReadOnlyList<LookupOption> GenderOptions() => BuildOptions("gender", Genders, false);
    public static IReadOnlyList<LookupOption> DoctrineOptions() => BuildOptions("doctrine", Doctrines, false);
    public static IReadOnlyList<LookupOption> VoiceToneOptions() => BuildOptions("voice", VoiceTones, true);
    public static IReadOnlyList<LookupOption> TraitOptions() => BuildOptions("trait", Traits, true);
    public static IReadOnlyList<LookupOption> TacticOptions() => BuildOptions("tactic", Tactics, true);
    public static IReadOnlyList<LookupOption> PolicyOptions() => BuildOptions("policy", Policies, true);
    public static IReadOnlyList<LookupOption> FormationBitOptions() => BuildOptions("formation", FormationBits, false);

    public static bool TryResolveGender(string value, out int id) => TryResolveName("gender", Genders, value, out id);
    public static bool TryResolveDoctrine(string value, out int id) => TryResolveName("doctrine", Doctrines, value, out id);
    public static bool TryResolveVoiceTone(string value, out int id) => TryResolveName("voice", VoiceTones, value, out id);
    public static bool TryResolveTrait(string value, out int id) => TryResolveName("trait", Traits, value, out id);
    public static bool TryResolveTactic(string value, out int id) => TryResolveName("tactic", Tactics, value, out id);
    public static bool TryResolvePolicy(string value, out int id) => TryResolveName("policy", Policies, value, out id);

    public static string FormationName(int mask)
    {
        if (mask == 0) return string.Empty;
        if (TryOverride("formation", mask, out var exactName)) return exactName;
        var names = FormationBits
            .Where(x => (mask & x.Key) != 0)
            .Select(x => TryOverride("formation", x.Key, out var name) ? name : x.Value)
            .ToList();
        var knownMask = FormationBits.Keys.Aggregate(0, (value, bit) => value | bit);
        var unknownMask = mask & ~knownMask;
        if (unknownMask != 0) names.Add($"0x{unknownMask:X4}");
        return names.Count == 0 ? $"0x{mask:X4}" : string.Join(" / ", names);
    }

    public static bool TryResolveFormationMask(string value, out int mask)
    {
        mask = 0;
        if (TryNumber(value, out var numeric))
        {
            mask = numeric;
            return true;
        }
        if (TryResolveName("formation", FormationBits, value, out var exactMask))
        {
            mask = exactMask;
            return true;
        }
        var found = false;
        foreach (var part in SplitLookupValues(value))
        {
            if (TryResolveName("formation", FormationBits, part, out var bit))
            {
                mask |= bit;
                found = true;
            }
        }
        return found;
    }

    public static string JoinNames(IEnumerable<int> values, Func<int, string> resolver) =>
        string.Join(" / ", values.Where(x => x != 0).Select(resolver));

    public static IReadOnlyList<string> SplitLookupValues(string value) =>
        (value ?? string.Empty).Split(new[] { '/', ',', ';', '|', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    public static void LoadDefaultOverrides()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "san14_lookup.tsv"),
            Path.Combine(AppContext.BaseDirectory, "lookups", "san14_lookup.tsv"),
            Path.Combine(Directory.GetCurrentDirectory(), "tool", "San14OfficerTool", "lookups", "san14_lookup.tsv"),
            Path.Combine(Directory.GetCurrentDirectory(), "lookups", "san14_lookup.tsv")
        };
        foreach (var path in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (File.Exists(path)) LoadOverrides(path);
        }
    }

    public static void LoadCustomPersonalities(string path)
    {
        const int recordSize = 63;
        const int recordCount = 100;
        const int nameOffset = 3;
        const int nameChars = 6;
        const int customTraitBase = 256;
        if (!File.Exists(path)) return;
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length < recordSize) return;
        if (!Overrides.TryGetValue("trait", out var table))
        {
            table = new Dictionary<int, string>();
            Overrides["trait"] = table;
        }
        var count = Math.Min(recordCount, bytes.Length / recordSize);
        for (var index = 0; index < count; index++)
        {
            var name = BinaryText.ReadFixedUtf16(bytes, index * recordSize + nameOffset, nameChars).Trim();
            if (!string.IsNullOrWhiteSpace(name)) table[customTraitBase + index] = name;
        }
    }

    private static void LoadDefaultCustomPersonalities()
    {
        try
        {
            var userdata = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam", "userdata");
            if (!Directory.Exists(userdata)) return;
            foreach (var userDirectory in Directory.EnumerateDirectories(userdata))
            {
                var path = Path.Combine(userDirectory, San14Constants.AppId.ToString(), "remote", "editpersonality.s14");
                if (File.Exists(path))
                {
                    LoadCustomPersonalities(path);
                    return;
                }
            }
        }
        catch { }
    }

    public static void LoadOverrides(string path)
    {
        foreach (var rawLine in File.ReadLines(path))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var parts = line.Split('\t');
            if (parts.Length < 3 || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)) continue;
            var kind = parts[0].Trim();
            var name = parts[2].Trim();
            if (!Overrides.TryGetValue(kind, out var table))
            {
                table = new Dictionary<int, string>();
                Overrides[kind] = table;
            }
            table[id] = name;
        }
    }

    private static IReadOnlyList<LookupOption> BuildOptions(string kind, Dictionary<int, string> names, bool includeEmpty)
    {
        var values = new SortedDictionary<int, string>();
        if (includeEmpty) values[0] = "(none)";
        foreach (var pair in names) values[pair.Key] = pair.Value;
        if (Overrides.TryGetValue(kind, out var overrides))
        {
            foreach (var pair in overrides) values[pair.Key] = pair.Value;
        }
        return values.Select(x => new LookupOption(x.Key, x.Key == 0 ? x.Value : $"{x.Value} ({x.Key})")).ToList();
    }

    private static string NameOrId(string kind, Dictionary<int, string> names, int value)
    {
        if (value == 0) return string.Empty;
        if (TryOverride(kind, value, out var overrideName)) return overrideName;
        return names.TryGetValue(value, out var name) ? name : $"#{value}";
    }

    private static bool TryResolveName(string kind, Dictionary<int, string> names, string value, out int id)
    {
        id = 0;
        if (string.IsNullOrWhiteSpace(value)) return false;
        var text = value.Trim();
        if (TryNumber(text, out id)) return true;
        if (text.StartsWith('#') && TryNumber(text[1..], out id)) return true;
        var normalized = NormalizeName(text);
        if (Overrides.TryGetValue(kind, out var overrides))
        {
            foreach (var pair in overrides)
            {
                if (NormalizeName(pair.Value) == normalized) { id = pair.Key; return true; }
            }
        }
        foreach (var pair in names)
        {
            if (NormalizeName(pair.Value) == normalized) { id = pair.Key; return true; }
        }
        return false;
    }

    private static bool TryNumber(string value, out int result)
    {
        value = value.Trim();
        if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) return int.TryParse(value[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out result);
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
    }

    private static string NormalizeName(string value) =>
        value.Trim().Replace(" ", string.Empty, StringComparison.Ordinal).Replace("_", string.Empty, StringComparison.Ordinal).ToLowerInvariant();

    private static bool TryOverride(string kind, int value, out string name)
    {
        if (Overrides.TryGetValue(kind, out var table) && table.TryGetValue(value, out var overrideName))
        {
            name = overrideName;
            return true;
        }
        name = string.Empty;
        return false;
    }
}

public sealed class LookupOption
{
    public LookupOption(int id, string display)
    {
        Id = id;
        Display = display;
    }

    public int Id { get; }
    public string Display { get; }
    public bool IsStrongTrait => FamilyGenerationLookup.IsStrongTrait(Display);

    // The custom ComboBox template falls back to ToString() for its collapsed
    // selection box. Keep the selected value readable as well as the drop-down.
    public override string ToString() => Display;
}
