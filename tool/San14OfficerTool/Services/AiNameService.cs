using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using San14OfficerTool.Models;

namespace San14OfficerTool.Services;

internal enum NameGenerationMode
{
    Full,
    FamilyOnly,
    GivenOnly,
    AiGivenOnly,
    AiFull
}

internal sealed class AiNameService
{
    private const int MaxNameChars = San14Constants.NameTextChars;
    private const int MaxReadingChars = San14Constants.ReadingTextChars * 2;

    private static readonly GeneratedOfficerName[] FamilySeeds =
    {
        new("八咫烏", "", "ヤタガラス"),
        new("不知火", "", "シラヌイ"),
        new("望月", "", "モチヅキ"),
        new("月読", "", "ツクヨミ"),
        new("葛葉", "", "クズハ"),
        new("鞍馬", "", "クラマ"),
        new("風魔", "", "フウマ"),
        new("夜叉", "", "ヤシャ"),
        new("鬼灯", "", "ホオズキ"),
        new("白蛇", "", "ハクジャ"),
        new("朱雀", "", "スザク"),
        new("黒曜", "", "コクヨウ"),
        new("影縫", "", "カゲヌイ"),
        new("天羽", "", "アマハ"),
        new("雪代", "", "ユキシロ"),
        new("花筐", "", "ハナガタミ"),
        new("常世", "", "トコヨ"),
        new("蓬莱", "", "ホウライ"),
        new("鈴鹿", "", "スズカ"),
        new("百鬼", "", "ヒャッキ"),
        new("暁", "", "アカツキ"),
        new("朧", "", "オボロ"),
        new("霞", "", "カスミ"),
        new("御影", "", "ミカゲ")
    };

    private static readonly GeneratedOfficerName[] GivenSeeds =
    {
        new("", "睦月", "ムツキ"),
        new("", "如月", "キサラギ"),
        new("", "弥生", "ヤヨイ"),
        new("", "卯月", "ウヅキ"),
        new("", "皐月", "サツキ"),
        new("", "水無月", "ミナヅキ"),
        new("", "文月", "フミヅキ"),
        new("", "葉月", "ハヅキ"),
        new("", "長月", "ナガツキ"),
        new("", "神無月", "カンナヅキ"),
        new("", "霜月", "シモツキ"),
        new("", "師走", "シワス"),
        new("", "花霞", "ハナガスミ"),
        new("", "夕霧", "ユウギリ"),
        new("", "小夜", "サヨ"),
        new("", "初音", "ハツネ"),
        new("", "鈴音", "スズネ"),
        new("", "桔梗", "キキョウ"),
        new("", "竜胆", "リンドウ"),
        new("", "薄紅", "ウスベニ"),
        new("", "朝顔", "アサガオ"),
        new("", "忍冬", "スイカズラ"),
        new("", "蛍火", "ホタルビ"),
        new("", "玉響", "タマユラ"),
        new("", "羽衣", "ハゴロモ"),
        new("", "朧月", "オボロヅキ"),
        new("", "桜花", "オウカ"),
        new("", "花蓮", "カレン"),
        new("", "花菱", "ハナビシ"),
        new("", "鈴蘭", "スズラン"),
        new("", "撫子", "ナデシコ"),
        new("", "菖蒲", "アヤメ"),
        new("", "椿", "ツバキ"),
        new("", "葵", "アオイ"),
        new("", "藤花", "フジカ"),
        new("", "藤乃", "フジノ"),
        new("", "蓮華", "レンゲ"),
        new("", "桃花", "トウカ"),
        new("", "紅葉", "モミジ"),
        new("", "若菜", "ワカナ"),
        new("", "紫苑", "シオン"),
        new("", "沙羅", "サラ"),
        new("", "芙蓉", "フヨウ"),
        new("", "白百合", "シラユリ"),
        new("", "千草", "チグサ"),
        new("", "月詠", "ツクヨミ"),
        new("", "月乃", "ツキノ"),
        new("", "月影", "ツキカゲ"),
        new("", "星乃", "ホシノ"),
        new("", "星羅", "セイラ"),
        new("", "夜羽", "ヨハ"),
        new("", "夜見", "ヨミ"),
        new("", "雪音", "ユキネ"),
        new("", "雪華", "セッカ"),
        new("", "氷雨", "ヒサメ"),
        new("", "霞", "カスミ"),
        new("", "霧乃", "キリノ"),
        new("", "雫", "シズク"),
        new("", "澪", "ミオ"),
        new("", "水緒", "ミオ"),
        new("", "珠洲", "スズ"),
        new("", "珠音", "タマネ"),
        new("", "千早", "チハヤ"),
        new("", "千代", "チヨ"),
        new("", "千歳", "チトセ"),
        new("", "千尋", "チヒロ"),
        new("", "朱音", "アカネ"),
        new("", "紅音", "アカネ"),
        new("", "緋桜", "ヒオウ"),
        new("", "緋月", "ヒヅキ"),
        new("", "蒼月", "ソウゲツ"),
        new("", "翠雨", "スイウ"),
        new("", "瑠璃", "ルリ"),
        new("", "琥珀", "コハク"),
        new("", "玻璃", "ハリ"),
        new("", "真朱", "マソホ"),
        new("", "白妙", "シロタエ"),
        new("", "常磐", "トキワ"),
        new("", "久遠", "クオン"),
        new("", "刹那", "セツナ"),
        new("", "六花", "リッカ"),
        new("", "風音", "カザネ"),
        new("", "風花", "カザハナ"),
        new("", "早霧", "サギリ"),
        new("", "早蕨", "サワラビ"),
        new("", "伊吹", "イブキ"),
        new("", "巴", "トモエ"),
        new("", "静", "シズカ"),
        new("", "千景", "チカゲ"),
        new("", "弓月", "ユヅキ"),
        new("", "琴音", "コトネ"),
        new("", "舞華", "マイカ"),
        new("", "鈴鹿", "スズカ"),
        new("", "葛葉", "クズハ"),
        new("", "狐火", "キツネビ"),
        new("", "蛇目", "ジャノメ"),
        new("", "玉藻", "タマモ"),
        new("", "羽黒", "ハグロ"),
        new("", "鵺", "ヌエ"),
        new("", "鴉羽", "カラスバ"),
        new("", "朧", "オボロ"),
        new("", "霞夜", "カスミヤ"),
        new("", "百夜", "モモヨ"),
        new("", "静夜", "シズヤ")
    };

    private static readonly GeneratedOfficerName[] GivenPrefixes =
    {
        new("", "花", "ハナ"),
        new("", "月", "ツキ"),
        new("", "雪", "ユキ"),
        new("", "星", "ホシ"),
        new("", "夜", "ヨ"),
        new("", "小夜", "サヨ"),
        new("", "鈴", "スズ"),
        new("", "玉", "タマ"),
        new("", "風", "カザ"),
        new("", "霧", "キリ"),
        new("", "霞", "カスミ"),
        new("", "影", "カゲ"),
        new("", "白", "シラ"),
        new("", "緋", "ヒ"),
        new("", "蒼", "アオ"),
        new("", "藤", "フジ"),
        new("", "桜", "サクラ")
    };

    private static readonly GeneratedOfficerName[] GivenSuffixes =
    {
        new("", "音", "ネ"),
        new("", "乃", "ノ"),
        new("", "霞", "ガスミ"),
        new("", "霧", "ギリ"),
        new("", "月", "ヅキ"),
        new("", "花", "カ"),
        new("", "華", "カ"),
        new("", "羽", "ハ"),
        new("", "火", "ビ"),
        new("", "夜", "ヤ"),
        new("", "緒", "オ"),
        new("", "葉", "ハ"),
        new("", "姫", "ヒメ"),
        new("", "衣", "イ"),
        new("", "影", "カゲ"),
        new("", "雪", "ユキ")
    };

    private static readonly IReadOnlyDictionary<string, string> ExtraFamilyReadings =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["卍"] = "マンジ"
        };

    public string LastGenerationSource { get; private set; } = "offline fallback";

    public string LastPrompt { get; private set; } = string.Empty;

    public async Task<GeneratedOfficerName> GenerateAsync(
        OfficerRecord record,
        string faceName,
        IEnumerable<OfficerRecord> allRecords,
        string? faceImagePath = null,
        NameGenerationMode mode = NameGenerationMode.Full,
        string? promptOverride = null,
        AiGenerationSettings? aiSettings = null,
        bool givenReadingOnly = false)
    {
        LastPrompt = string.IsNullOrWhiteSpace(promptOverride)
            ? BuildPrompt(record, allRecords, faceImagePath, mode, givenReadingOnly)
            : promptOverride;

        if (mode is NameGenerationMode.AiGivenOnly or NameGenerationMode.AiFull)
        {
            var agentResult = await AiAgentProcessRunner.RunAsync(LastPrompt, faceImagePath, $"name_{mode}", aiSettings);
            if (TryParseName(agentResult?.Output, out var generatedByAgent))
            {
                LastGenerationSource = agentResult!.Source;
                return FinalizeGenerated(record, generatedByAgent, mode, givenReadingOnly);
            }

            var endpointResult = await TryGenerateWithEndpointAsync(LastPrompt, mode);
            if (TryParseName(endpointResult, out var generatedByEndpoint))
            {
                LastGenerationSource = "OpenAI-compatible endpoint";
                return FinalizeGenerated(record, generatedByEndpoint, mode, givenReadingOnly);
            }
        }

        LastGenerationSource = "offline fallback";
        return FinalizeGenerated(record, GenerateOffline(record, allRecords, mode), mode, givenReadingOnly);
    }

    public string BuildPrompt(
        OfficerRecord record,
        IEnumerable<OfficerRecord> allRecords,
        string? faceImagePath,
        NameGenerationMode mode,
        bool givenReadingOnly = false)
    {
        var motif = BuildMotifHint(record);
        var usedNames = string.Join("、", allRecords
            .Where(x => x.IsUsed)
            .Select(x => x.DisplayName)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct()
            .Take(80));
        var faceLine = string.IsNullOrWhiteSpace(faceImagePath)
            ? "顔画像: 利用不可。能力値と口調から雰囲気を推定する。"
            : $"顔画像: {faceImagePath}";
        var outputRule = givenReadingOnly
            ? "出力は1行だけ、タブ区切りで『姓<TAB>名<TAB>新しい名だけの読み』。3列目に姓の読みを含めない。"
            : "出力は1行だけ、タブ区切りで『姓<TAB>名<TAB>姓+名の読み』。";
        var readingRule = givenReadingOnly
            ? $"読みは新しい名だけのカタカナ読み。最大{MaxReadingChars}文字。"
            : $"読みは姓+名を続けたカタカナ読み。最大{MaxReadingChars}文字。";
        var examples = givenReadingOnly
            ? "卍\t睦月\tムツキ\n卍\t花霞\tハナガスミ"
            : "八咫烏\t睦月\tヤタガラスムツキ\n不知火\t花霞\tシラヌイハナガスミ";
        var modeLine = mode switch
        {
            NameGenerationMode.FamilyOnly => $"生成対象: 姓だけ。名は必ず現在の「{record.GivenName}」のまま固定する。出力は 新しい姓<TAB>{record.GivenName}<TAB>新しい姓+現在の名の読み。",
            NameGenerationMode.GivenOnly => $"生成対象: 名だけ。姓は必ず現在の「{record.FamilyName}」のまま固定する。{(givenReadingOnly ? "3列目は新しい名だけの読み。" : "3列目は現在の姓+新しい名の読み。")}",
            NameGenerationMode.AiGivenOnly => $"生成対象: 名だけ。姓は必ず現在の「{record.FamilyName}」のまま固定する。AIAGENT向けに、名は完全ランダム寄りで世界観・伝説・忍者・侍・妖怪・花・季節を自由に混ぜる。{(givenReadingOnly ? "3列目は新しい名だけの読み。" : "3列目は現在の姓+新しい名の読み。")}",
            NameGenerationMode.AiFull => "生成対象: 姓と名の両方。AIAGENT向けに、姓も名も完全ランダム寄りで世界観・伝説・忍者・侍・妖怪・花・季節を自由に混ぜる。出力は 新しい姓<TAB>新しい名<TAB>新しい姓+新しい名の読み。",
            _ => "生成対象: 姓と名の両方。出力は 新しい姓<TAB>新しい名<TAB>新しい姓+新しい名の読み。"
        };

        return $"""
            三国志14の新武将向けに、伝説・架空・忍者・侍・妖怪・花・季節の要素を混ぜた名前を1つ作ってください。
            {outputRule} 説明、候補リスト、Markdownは禁止。

            {modeLine}

            例:
            {examples}

            制約:
            - 姓は1〜3文字、名は1〜3文字。
            - 名は女性っぽく、ただし現代名すぎない。花、季節、月、霞、霧、鈴、古語、伝承に寄せる。月名だけに偏らず、花・天象・色彩・音・水辺・妖異から広く選ぶ。
            - 姓は氏族・異名・忍び・武家・妖怪・神話の気配があるものにする。
            - 実在歴史人物の断定的な名前は避ける。完全架空でよい。
            - {readingRule}
            - 既存名と重複しない。

            材料:
            現在名: {record.DisplayName}
            固定する姓の読み: {(SuggestFamilyReading(record).Length > 0 ? SuggestFamilyReading(record) : record.Reading)}
            性別: {record.GenderText}
            能力: 統率{record.Leadership} 武力{record.War} 知力{record.Intelligence} 政治{record.Politics} 魅力{record.Charm}
            個性: {record.TraitsText}
            戦法: {record.TacticsText}
            陣形: {record.FormationText}
            主義/政策: {record.DoctrineText} / {record.PolicyText}
            口調: {record.VoiceToneText}
            {faceLine}
            推奨モチーフ: {motif}
            既存名: {usedNames}
            """;
    }

    private static string BuildMotifHint(OfficerRecord record)
    {
        var hints = new List<string> { "花", "季節", "月", "忍者", "侍", "妖怪", "伝説" };
        if (record.Intelligence >= 90)
        {
            hints.Add("陰陽師");
            hints.Add("軍師");
        }

        if (record.War >= 90)
        {
            hints.Add("剣豪");
            hints.Add("武家");
        }

        if (record.Charm >= 90)
        {
            hints.Add("姫君");
            hints.Add("巫女");
        }

        if (record.Leadership >= 90)
        {
            hints.Add("一門の旗頭");
        }

        return string.Join("、", hints.OrderBy(_ => Random.Shared.Next()).Take(5));
    }

    private static async Task<string?> TryGenerateWithAgentAsync(string prompt, string? faceImagePath, NameGenerationMode mode)
    {
        var command = Environment.GetEnvironmentVariable("SAN14_AI_AGENT_COMMAND");
        if (string.IsNullOrWhiteSpace(command))
        {
            return null;
        }

        var timeoutSeconds = ParseTimeoutSeconds(Environment.GetEnvironmentVariable("SAN14_AI_AGENT_TIMEOUT_SEC"));
        var tempRoot = Path.Combine(Path.GetTempPath(), "San14OfficerTool", "aiagent");
        Directory.CreateDirectory(tempRoot);

        var id = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
        var promptPath = Path.Combine(tempRoot, $"name_{mode}_prompt_{id}.txt");
        var outputPath = Path.Combine(tempRoot, $"name_{mode}_output_{id}.txt");
        await File.WriteAllTextAsync(promptPath, prompt, Encoding.UTF8);

        var args = Environment.GetEnvironmentVariable("SAN14_AI_AGENT_ARGS");
        var usesStdin = string.IsNullOrWhiteSpace(args);
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = command,
            UseShellExecute = false,
            RedirectStandardInput = usesStdin,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        if (!usesStdin)
        {
            foreach (var argument in SplitArguments(args!))
            {
                process.StartInfo.ArgumentList.Add(
                    argument
                        .Replace("{promptFile}", promptPath, StringComparison.OrdinalIgnoreCase)
                        .Replace("{outputFile}", outputPath, StringComparison.OrdinalIgnoreCase)
                        .Replace("{imageFile}", faceImagePath ?? string.Empty, StringComparison.OrdinalIgnoreCase));
            }
        }

        try
        {
            process.Start();
            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();

            if (usesStdin)
            {
                await process.StandardInput.WriteAsync(prompt);
                process.StandardInput.Close();
            }

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            await process.WaitForExitAsync(cts.Token);
            var stdout = await stdoutTask;
            _ = await stderrTask;

            if (File.Exists(outputPath))
            {
                var output = await File.ReadAllTextAsync(outputPath, Encoding.UTF8);
                if (!string.IsNullOrWhiteSpace(output))
                {
                    return output;
                }
            }

            return process.ExitCode == 0 && !string.IsNullOrWhiteSpace(stdout) ? stdout : null;
        }
        catch
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // Ignore cleanup failures; generation falls back safely.
            }

            return null;
        }
    }

    private static async Task<string?> TryGenerateWithEndpointAsync(string prompt, NameGenerationMode mode)
    {
        var endpoint = Environment.GetEnvironmentVariable("SAN14_AI_ENDPOINT");
        var apiKey = Environment.GetEnvironmentVariable("SAN14_AI_API_KEY");
        var model = Environment.GetEnvironmentVariable("SAN14_AI_MODEL") ?? "gpt-4.1-mini";

        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(apiKey))
        {
            return null;
        }

        try
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            var payload = new
            {
                model,
                messages = new[]
                {
                    new { role = "system", content = $"You generate concise fictional Japanese names for San14 custom officers. Mode: {mode}. Return exactly one TSV line: family, given, katakana reading. No explanation." },
                    new { role = "user", content = prompt }
                },
                temperature = mode is NameGenerationMode.AiGivenOnly or NameGenerationMode.AiFull ? 1.3 : 1.05
            };
            using var response = await client.PostAsync(
                endpoint,
                new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));
            response.EnsureSuccessStatusCode();
            using var stream = await response.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(stream);
            return doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();
        }
        catch
        {
            return null;
        }
    }

    private static GeneratedOfficerName GenerateOffline(OfficerRecord record, IEnumerable<OfficerRecord> allRecords, NameGenerationMode mode)
    {
        var used = allRecords
            .Where(x => x.IsUsed)
            .Select(x => x.DisplayName)
            .ToHashSet(StringComparer.Ordinal);

        for (var attempt = 0; attempt < 120; attempt++)
        {
            var family = mode is NameGenerationMode.GivenOnly or NameGenerationMode.AiGivenOnly
                ? ExistingFamily(record)
                : PickFamily(record);
            var given = mode == NameGenerationMode.FamilyOnly
                ? ExistingGiven(record)
                : PickGiven(record);
            var generated = NormalizeName(new GeneratedOfficerName(family.FamilyName, given.GivenName, family.Reading + given.Reading));
            if (IsFreshName(record, generated, used, mode))
            {
                return generated;
            }
        }

        var fallbackFamily = mode is NameGenerationMode.GivenOnly or NameGenerationMode.AiGivenOnly ? ExistingFamily(record) : FamilySeeds[Random.Shared.Next(FamilySeeds.Length)];
        var fallbackGiven = mode == NameGenerationMode.FamilyOnly ? ExistingGiven(record) : GivenSeeds[Random.Shared.Next(GivenSeeds.Length)];
        return NormalizeName(new GeneratedOfficerName(fallbackFamily.FamilyName, fallbackGiven.GivenName, fallbackFamily.Reading + fallbackGiven.Reading));
    }

    private static bool IsFreshName(
        OfficerRecord record,
        GeneratedOfficerName generated,
        HashSet<string> used,
        NameGenerationMode mode)
    {
        if (generated.DisplayName == record.DisplayName || used.Contains(generated.DisplayName))
        {
            return false;
        }

        if (mode is NameGenerationMode.GivenOnly or NameGenerationMode.AiGivenOnly && generated.GivenName == record.GivenName)
        {
            return false;
        }

        if (mode == NameGenerationMode.FamilyOnly && generated.FamilyName == record.FamilyName)
        {
            return false;
        }

        return true;
    }
    private static GeneratedOfficerName PickFamily(OfficerRecord record)
    {
        if (record.Intelligence >= 95 && Random.Shared.NextDouble() < 0.35)
        {
            return PickByName("月読", "葛葉", "常世", "蓬莱", "御影");
        }

        if (record.War >= 95 && Random.Shared.NextDouble() < 0.35)
        {
            return PickByName("風魔", "鞍馬", "夜叉", "朱雀", "黒曜");
        }

        if (record.Charm >= 95 && Random.Shared.NextDouble() < 0.35)
        {
            return PickByName("花筐", "雪代", "鈴鹿", "天羽", "霞");
        }

        return FamilySeeds[Random.Shared.Next(FamilySeeds.Length)];
    }

    private static GeneratedOfficerName PickGiven(OfficerRecord record)
    {
        if (Random.Shared.NextDouble() < 0.38)
        {
            return BuildCompositeGiven();
        }

        if (record.Charm >= 95 && Random.Shared.NextDouble() < 0.45)
        {
            return PickByName("花霞", "鈴音", "桔梗", "薄紅", "朝顔", "白百合", "風花", "舞華", "藤乃", "蓮華");
        }

        if (record.Intelligence >= 95 && Random.Shared.NextDouble() < 0.35)
        {
            return PickByName("玉響", "小夜", "朧月", "蛍火", "神無月", "月詠", "久遠", "刹那", "玻璃", "常磐");
        }

        if (record.War >= 95 && Random.Shared.NextDouble() < 0.25)
        {
            return PickByName("巴", "千早", "弓月", "伊吹", "早霧", "狐火", "鴉羽", "羽黒");
        }

        return GivenSeeds[Random.Shared.Next(GivenSeeds.Length)];
    }

    private static GeneratedOfficerName BuildCompositeGiven()
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var prefix = GivenPrefixes[Random.Shared.Next(GivenPrefixes.Length)];
            var suffix = GivenSuffixes[Random.Shared.Next(GivenSuffixes.Length)];
            var given = prefix.GivenName + suffix.GivenName;
            if (given.Length is >= 2 and <= MaxNameChars)
            {
                return new GeneratedOfficerName(string.Empty, given, prefix.Reading + suffix.Reading);
            }
        }

        return GivenSeeds[Random.Shared.Next(GivenSeeds.Length)];
    }

    private static GeneratedOfficerName PickByName(params string[] names)
    {
        var name = names[Random.Shared.Next(names.Length)];
        return FamilySeeds.Concat(GivenSeeds).First(x => x.FamilyName == name || x.GivenName == name);
    }

    private static GeneratedOfficerName ExistingFamily(OfficerRecord record)
    {
        var known = FamilySeeds.FirstOrDefault(x => x.FamilyName == record.FamilyName);
        var suggested = SuggestFamilyReading(record);
        var reading = !string.IsNullOrWhiteSpace(known.Reading)
            ? known.Reading
            : !string.IsNullOrWhiteSpace(suggested)
                ? suggested
                : ExtractCurrentFamilyReading(record);
        return new GeneratedOfficerName(record.FamilyName, string.Empty, reading);
    }

    private static GeneratedOfficerName ExistingGiven(OfficerRecord record)
    {
        var known = GivenSeeds.FirstOrDefault(x => x.GivenName == record.GivenName);
        var reading = !string.IsNullOrWhiteSpace(known.Reading)
            ? known.Reading
            : ExtractCurrentGivenReading(record);
        return new GeneratedOfficerName(string.Empty, record.GivenName, reading);
    }

    private static string ExtractCurrentFamilyReading(OfficerRecord record)
    {
        var knownGivenReading = GivenSeeds.FirstOrDefault(x => x.GivenName == record.GivenName).Reading;
        if (!string.IsNullOrWhiteSpace(knownGivenReading) && record.Reading.EndsWith(knownGivenReading, StringComparison.Ordinal))
        {
            return record.Reading[..^knownGivenReading.Length];
        }

        return record.Reading;
    }

    private static string ExtractCurrentGivenReading(OfficerRecord record)
    {
        var knownFamilyReading = FamilySeeds.FirstOrDefault(x => x.FamilyName == record.FamilyName).Reading;
        if (!string.IsNullOrWhiteSpace(knownFamilyReading) && record.Reading.StartsWith(knownFamilyReading, StringComparison.Ordinal))
        {
            return record.Reading[knownFamilyReading.Length..];
        }

        return string.Empty;
    }

    public static string SuggestFamilyReading(OfficerRecord record)
    {
        var known = FamilySeeds.FirstOrDefault(x => x.FamilyName == record.FamilyName).Reading;
        if (!string.IsNullOrWhiteSpace(known)) return known;
        if (ExtraFamilyReadings.TryGetValue(record.FamilyName, out var extra)) return extra;

        var knownGiven = GivenSeeds.FirstOrDefault(x => x.GivenName == record.GivenName).Reading;
        if (!string.IsNullOrWhiteSpace(knownGiven) && record.Reading.EndsWith(knownGiven, StringComparison.Ordinal))
        {
            return record.Reading[..^knownGiven.Length];
        }

        return string.Empty;
    }

    private static GeneratedOfficerName FinalizeGenerated(
        OfficerRecord record,
        GeneratedOfficerName generated,
        NameGenerationMode mode,
        bool givenReadingOnly)
    {
        var applied = ApplyMode(record, generated, mode);
        if (!givenReadingOnly) return applied;

        var familyReading = SuggestFamilyReading(record);
        if (string.IsNullOrWhiteSpace(familyReading)) familyReading = record.Reading;
        var givenReading = applied.Reading;
        if (!string.IsNullOrWhiteSpace(familyReading) && givenReading.StartsWith(familyReading, StringComparison.Ordinal))
        {
            givenReading = givenReading[familyReading.Length..];
        }

        return NormalizeName(new GeneratedOfficerName(applied.FamilyName, applied.GivenName, givenReading));
    }
    private static GeneratedOfficerName ApplyMode(OfficerRecord record, GeneratedOfficerName generated, NameGenerationMode mode)
    {
        generated = NormalizeName(generated);
        return mode switch
        {
            NameGenerationMode.FamilyOnly => NormalizeName(new GeneratedOfficerName(generated.FamilyName, record.GivenName, generated.Reading)),
            NameGenerationMode.GivenOnly or NameGenerationMode.AiGivenOnly => NormalizeName(new GeneratedOfficerName(record.FamilyName, generated.GivenName, generated.Reading)),
            _ => generated
        };
    }

    private static bool TryParseName(string? text, out GeneratedOfficerName generated)
    {
        generated = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var cleaned = StripCodeFence(text).Trim();
        if (TryParseJson(cleaned, out generated))
        {
            generated = NormalizeName(generated);
            return IsValid(generated);
        }

        if (TryParseLabeled(cleaned, out generated))
        {
            generated = NormalizeName(generated);
            return IsValid(generated);
        }

        var line = cleaned
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();
        if (line is null)
        {
            return false;
        }

        var separators = new[] { '\t', ',', '，', '、', '|', '/', ' ', '　' };
        var parts = line.Split(separators, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            return false;
        }

        generated = NormalizeName(new GeneratedOfficerName(parts[0], parts[1], parts.Length >= 3 ? parts[2] : string.Empty));
        return IsValid(generated);
    }

    private static bool TryParseJson(string text, out GeneratedOfficerName generated)
    {
        generated = default;
        if (!text.StartsWith('{'))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            var family = GetString(root, "family", "familyName", "surname", "姓", "氏");
            var given = GetString(root, "given", "givenName", "firstName", "name", "名");
            var reading = GetString(root, "reading", "yomi", "kana", "読み", "よみ");
            generated = new GeneratedOfficerName(family, given, reading);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryParseLabeled(string text, out GeneratedOfficerName generated)
    {
        var family = MatchLabel(text, "姓|氏|苗字|Family|family|Surname|surname");
        var given = MatchLabel(text, "名|Given|given|FirstName|firstName");
        var reading = MatchLabel(text, "読み|よみ|Yomi|yomi|Reading|reading|Kana|kana");
        generated = new GeneratedOfficerName(family, given, reading);
        return !string.IsNullOrWhiteSpace(family) && !string.IsNullOrWhiteSpace(given);
    }

    private static string MatchLabel(string text, string labelPattern)
    {
        var match = Regex.Match(text, $"(?:{labelPattern})\\s*[:：=]\\s*([^\\s,，、/|]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? match.Groups[1].Value : string.Empty;
    }

    private static string GetString(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String)
            {
                return property.GetString() ?? string.Empty;
            }
        }

        return string.Empty;
    }

    private static GeneratedOfficerName NormalizeName(GeneratedOfficerName value)
    {
        var family = Take(CleanNamePart(value.FamilyName), MaxNameChars);
        var given = Take(CleanNamePart(value.GivenName), MaxNameChars);
        var reading = Take(CleanReading(value.Reading), MaxReadingChars);
        return new GeneratedOfficerName(family, given, reading);
    }

    private static bool IsValid(GeneratedOfficerName value)
    {
        return !string.IsNullOrWhiteSpace(value.FamilyName)
            && !string.IsNullOrWhiteSpace(value.GivenName)
            && value.FamilyName.Length <= MaxNameChars
            && value.GivenName.Length <= MaxNameChars
            && !string.IsNullOrWhiteSpace(value.Reading)
            && value.Reading.Length <= MaxReadingChars;
    }

    private static string CleanNamePart(string value)
    {
        var cleaned = new string((value ?? string.Empty)
            .Where(ch => !char.IsWhiteSpace(ch) && !"\"'`「」『』（）()[]【】,，、。:：=".Contains(ch))
            .ToArray());
        cleaned = Regex.Replace(cleaned, "^(姓|氏|苗字|名|Family|Given|Surname|FirstName)", string.Empty, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return cleaned.Trim();
    }

    private static string CleanReading(string value)
    {
        var cleaned = new string((value ?? string.Empty)
            .Where(ch => !char.IsWhiteSpace(ch) && !"\"'`「」『』（）()[]【】,，、。:：=".Contains(ch))
            .ToArray());
        var builder = new StringBuilder(cleaned.Length);
        foreach (var ch in cleaned)
        {
            builder.Append(ch is >= 'ぁ' and <= 'ゖ' ? (char)(ch + 0x60) : ch);
        }

        return builder.ToString().Trim();
    }

    private static string Take(string value, int maxChars)
    {
        return value.Length <= maxChars ? value : value[..maxChars];
    }

    private static string StripCodeFence(string value)
    {
        return value
            .Replace("```tsv", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("```json", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("```", string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    private static int ParseTimeoutSeconds(string? value)
    {
        return int.TryParse(value, out var parsed) && parsed is >= 5 and <= 600 ? parsed : 120;
    }

    private static IReadOnlyList<string> SplitArguments(string args)
    {
        var matches = Regex.Matches(args, @"""([^""\\]*(?:\\.[^""\\]*)*)""|'([^'\\]*(?:\\.[^'\\]*)*)'|([^\s]+)");
        return matches
            .Select(match => match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Success ? match.Groups[2].Value : match.Groups[3].Value)
            .ToList();
    }
}

internal readonly record struct GeneratedOfficerName(string FamilyName, string GivenName, string Reading)
{
    public string DisplayName => FamilyName + GivenName;
}