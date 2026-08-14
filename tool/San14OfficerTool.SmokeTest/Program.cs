using System.Reflection;
using San14OfficerTool.Models;

const int trait1Offset = 0x0079;
const int formationOffset = 0x008B;
const int tactic1Offset = 0x008F;

var bytes = new byte[1159];
var record = new OfficerRecord(0, bytes)
{
    Trait1 = 71,
    Tactic1 = 152,
    Tactic2 = 167,
    FormationMask = 0x006A
};

Require(BitConverter.ToUInt16(bytes, trait1Offset) == 71, "Trait 71 was not stored at 0x0079.");
Require(bytes[tactic1Offset] == 152, "Tactic 152 was not stored at 0x008F.");
Require(bytes[tactic1Offset + 1] == 167, "Tactic 167 was not stored at 0x0090.");
Require(BitConverter.ToUInt16(bytes, formationOffset) == 0x006A, "Formation 0x006A was not stored at 0x008B.");

var lookupType = typeof(OfficerRecord).Assembly.GetType("San14OfficerTool.Services.San14Lookup", throwOnError: true)!;
var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
var tacticName = lookupType.GetMethod("TacticName", flags)!;
var formationName = lookupType.GetMethod("FormationName", flags)!;
var expectedTactics = new Dictionary<int, string>
{
    [152] = "功狗逆撃",
    [167] = "天衣無縫"
};

foreach (var expected in expectedTactics)
{
    var actual = (string)tacticName.Invoke(null, [expected.Key])!;
    Require(actual == expected.Value, $"Tactic {expected.Key} resolved to '{actual}'.");
}

var actualFormation = (string)formationName.Invoke(null, [0x006B])!;
Require(actualFormation == "魚鱗 / 雁行 / 鶴翼 / 長蛇 / 0x0001", $"Formation 0x006B resolved to '{actualFormation}'.");
var actualBoatFormation = (string)formationName.Invoke(null, [0x0800])!;
Require(actualBoatFormation == "走舸", $"Formation 0x0800 resolved to '{actualBoatFormation}'.");

var lookupOptionType = typeof(OfficerRecord).Assembly.GetType("San14OfficerTool.Services.LookupOption", throwOnError: true)!;
var lookupOption = Activator.CreateInstance(lookupOptionType, 167, "天衣無縫 (167)")!;
Require(lookupOption.ToString() == "天衣無縫 (167)", "Collapsed lookup selection does not use its display text.");

Console.WriteLine("PASS: confirmed tactics, formations, and collapsed lookup text resolve correctly.");
Console.WriteLine("Tactics: " + string.Join(", ", expectedTactics.Select(x => $"{x.Key}={x.Value}")));
Console.WriteLine($"Formations: 0x006B={actualFormation}, 0x0800={actualBoatFormation}");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
