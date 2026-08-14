using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using San14OfficerTool.Models;

namespace San14OfficerTool.Services;

internal sealed class AiBiographyService
{
    private const int MaxBiographyChars = San14Constants.BiographyTextChars;

    public string LastGenerationSource { get; private set; } = "offline fallback";

    public string BuildPrompt(
        OfficerRecord record,
        string faceName,
        IEnumerable<OfficerRecord>? allRecords = null,
        string? faceImagePath = null,
        string? generationContext = null,
        int variationIndex = 0)
    {
        var seed = CreateSeed(record, faceName);
        var strongest = StrongestStat(record);
        var relationText = BuildRelationshipText(record, seed.Relationship, allRecords);
        var worldText = BuildWorldContext(record, allRecords);
        var imageLine = string.IsNullOrWhiteSpace(faceImagePath)
            ? "顔画像: なし。名前、能力、関係、個性から雰囲気を推定する。"
            : $"顔画像: {faceImagePath}";

        return $"""
            あなたは『三国志14』の新武将列伝を書くAIAGENTです。
            公式列伝のように、人物紹介ではなく、乱世の記録・人間関係・事件の断片として書いてください。

            出力規則:
            - 本文だけを出力。見出し、解説、引用符、Markdownは禁止。
            - 最大{MaxBiographyChars}字。70-115字程度を目安にする。
            - 先頭を「{record.DisplayName}は」「〇〇は」の形にしない。名前を出す場合も文中に自然に置く。
            - 「架空の士」「架空の将」「フィクション」などのメタ表現は禁止。
            - ID、番号、FaceSlot、FaceNo、ファイル名、#コード、管理名は本文に出さない。
            - 能力値や個性名は直接列挙せず、智謀、武勇、政務、魅力、奇襲、治世などの描写へ変換する。
            - 親愛候補、同族、近い世代の新武将を使い、派閥、いざこざ、推挙、反目を自然に作る。嫌悪や血縁は新規に断定しない。
            - 姓「{record.FamilyName}」の家名・一門を最優先の物語軸にする。本人の役割、家中での立場、家名にまつわる功績や対立を本文の中心に置く。
            - 母親・母方の関係は補助情報であり必須ではない。使う場合も本文末尾に短い一節だけ置き、姓・一門の描写より目立たせない。「母方の縁で」から書き始めない。
            - 現在の列伝が母親・母方の縁から始まっていても、その構成は踏襲しない。姓・家名か本人の役割から書き始める。
            - 一括生成内の人物番号は{variationIndex + 1}。番号ごとに役割、事件、書き出しを変える。
            - 史実人物の史実を断定しない。新武将群の内部で起きた噂、推挙、敗戦、功績として膨らませる。
            - 口調は硬めの列伝調。「知られた」「称された」「推された」「退けた」「伝わる」などを使う。

            公式風の方向性:
            - 「○○の門下。」「○○の推挙で仕える。」「反対した。」「敗戦後、失脚した。」のように関係と出来事を置く。
            - ただの美文ではなく、功績と傷、親愛と反目を少し混ぜる。
            - 肩書きは必要なときだけ使う。「一門」「柱」「若手の旗頭」「軍議の反対派」「十本刀」「五杖」「四天王」などから偏らず選ぶ。

            創作シード:
            - 性格: {seed.Personality}
            - 顔の雰囲気: {seed.FaceAura}
            - 関係素材: {relationText}
            - 新武将群の俯瞰: {worldText}
            - 架空の功績: {seed.Achievement}
            - 弱点/噂: {seed.Flaw}
            - 象徴: {seed.Motif}
            - 文体: {seed.Tone}

            入力:
            名前: {record.DisplayName}
            読み: {record.Reading}
            性別: {record.GenderText}
            生没年の雰囲気: {BuildLifeProfile(record)}
            {imageLine}
            能力傾向: {BuildStatProfile(record)}
            最も目立つ能力: {strongest.Label}
            個性: {NaturalizeLookupText(record.TraitsText, "未詳の才")}
            戦法: {NaturalizeLookupText(record.TacticsText, "独自の兵法")}
            陣形: {NaturalizeLookupText(record.FormationText, "柔軟な布陣")}
            主義: {record.DoctrineText}
            政策: {record.PolicyText}
            声/口調の印象: {record.VoiceToneText}
            家系生成コンテキスト: {(string.IsNullOrWhiteSpace(generationContext) ? "個別生成" : generationContext)}
            現在の列伝（参考。主題や関係の重みづけは上記規則を優先）: {record.Biography}
            """;
    }
    public async Task<string> GenerateAsync(
        OfficerRecord record,
        string faceName,
        IEnumerable<OfficerRecord>? allRecords = null,
        string? faceImagePath = null,
        AiGenerationSettings? aiSettings = null,
        string? generationContext = null,
        int variationIndex = 0)
    {
        var prompt = BuildPrompt(record, faceName, allRecords, faceImagePath, generationContext, variationIndex);

        var agentResult = await AiAgentProcessRunner.RunAsync(prompt, faceImagePath, "bio", aiSettings);
        if (!string.IsNullOrWhiteSpace(agentResult?.Output))
        {
            LastGenerationSource = agentResult.Source;
            return NormalizeBiography(agentResult.Output, faceName, record.DisplayName);
        }

        var endpointResult = await TryGenerateWithEndpointAsync(prompt);
        if (!string.IsNullOrWhiteSpace(endpointResult))
        {
            LastGenerationSource = "OpenAI-compatible endpoint";
            return NormalizeBiography(endpointResult, faceName, record.DisplayName);
        }

        LastGenerationSource = "offline fallback";
        return NormalizeBiography(GenerateOffline(record, faceName, allRecords, variationIndex), faceName, record.DisplayName);
    }

    private static async Task<string?> TryGenerateWithAgentAsync(string prompt, string? faceImagePath)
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
        var promptPath = Path.Combine(tempRoot, $"bio_prompt_{id}.txt");
        var outputPath = Path.Combine(tempRoot, $"bio_output_{id}.txt");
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

    private static async Task<string?> TryGenerateWithEndpointAsync(string prompt)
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
                    new { role = "system", content = "You write concise Japanese fictional biographies for game custom officers. Make the surname and family lineage the main narrative anchor, followed by the officer's role, achievements, tactics, and personality. Maternal relationships are optional supporting detail only; if used, keep them to one short clause near the end and never begin with a maternal relationship. Return only the final biography text. Never output internal IDs, face file names, slot numbers, #codes, or meta phrases such as fictional officer. Do not start with the character name." },
                    new { role = "user", content = prompt }
                },
                temperature = 0.95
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

    private static string GenerateOffline(OfficerRecord record, string faceName, IEnumerable<OfficerRecord>? allRecords, int variationIndex)
    {
        var seed = CreateSeed(record, faceName);
        var strongest = StrongestStat(record);
        var relation = BuildRelationshipText(record, seed.Relationship, allRecords);
        var relationSentence = BuildRelationSentence(relation);
        var groupPhrase = BuildGroupPhrase(record, allRecords);
        var rolePhrase = BuildRolePhrase(record, strongest.Label);
        var familyAnchor = BuildFamilyAnchor(record);

        var patterns = new[]
        {
            $"{familyAnchor}に連なる{groupPhrase}。{seed.FaceAura}で距離を置かれたが、{seed.Achievement}。{relationSentence}",
            $"{rolePhrase}として{familyAnchor}中で推され、{seed.Flaw}との噂を退けて{seed.Achievement}。{relationSentence}",
            $"{seed.Personality}気性で知られ、{seed.Motif}を{familyAnchor}の旗印に{seed.Achievement}。{groupPhrase}と称された。",
            $"{familyAnchor}の軍議では姉妹と異なる策を唱えたが、{strongest.Label}を買われて{seed.Achievement}。{relationSentence}",
            $"若くして{familyAnchor}の使者を任され、{seed.Achievement}。後に{seed.Flaw}と評された。{relationSentence}",
            $"{familyAnchor}の内訌では調停を選び、{seed.Motif}を掲げて{seed.Achievement}。{groupPhrase}として名を残した。",
            $"{familyAnchor}の姉妹の中でも{seed.FaceAura}で知られ、{rolePhrase}を担った。{seed.Achievement}。{relationSentence}",
            $"{familyAnchor}の旧臣に育てられ、{seed.Personality}人物となる。{seed.Achievement}。{relationSentence}",
            $"{familyAnchor}での初陣では{seed.Flaw}と危ぶまれたが、{strongest.Label}を示して{seed.Achievement}。一門の信を得た。",
            $"家名より実を重んじる異端として{familyAnchor}中で孤立したが、{seed.Achievement}。{relationSentence}"
        };

        return patterns[Math.Abs(variationIndex) % patterns.Length];
    }

    private static string BuildFamilyAnchor(OfficerRecord record)
    {
        return string.IsNullOrWhiteSpace(record.FamilyName) ? "その一門" : $"{record.FamilyName}家";
    }

    private static string BuildGroupPhrase(OfficerRecord record, IEnumerable<OfficerRecord>? allRecords)
    {
        var records = allRecords?.Where(x => x.IsUsed && !ReferenceEquals(x, record)).ToList() ?? new List<OfficerRecord>();
        var sameFamily = records
            .Where(x => !string.IsNullOrWhiteSpace(record.FamilyName) && x.FamilyName == record.FamilyName)
            .Take(6)
            .ToList();

        if (sameFamily.Count >= 3)
        {
            var familyTitles = new[]
            {
                $"{record.FamilyName}四天王の一人",
                $"{record.FamilyName}十本刀に数えられた将",
                $"{record.FamilyName}一門の柱",
                $"{record.FamilyName}の若き旗頭",
                $"{record.FamilyName}門下の俊才",
                $"マギア・ヴェンデ（至高の五杖）の一角",
                $"{record.FamilyName}家中の反対派を束ねた将",
                $"一門の序列争いで名を上げた将"
            };
            return familyTitles[Random.Shared.Next(familyTitles.Length)];
        }

        if (sameFamily.Count > 0)
        {
            var peer = sameFamily[Random.Shared.Next(sameFamily.Count)].DisplayName;
            return $"{peer}ら同族と功を競った一門の俊才";
        }

        var near = records
            .OrderBy(x => Math.Abs(x.BirthYear - record.BirthYear))
            .ThenBy(x => Math.Abs(x.RecordIndex - record.RecordIndex))
            .FirstOrDefault();
        if (near is not null)
        {
            return $"{near.DisplayName}と同世代の旗頭";
        }

        return "新武将の中でも異彩を放つ将";
    }

    private static string BuildRolePhrase(OfficerRecord record, string strongestLabel)
    {
        if (record.Intelligence >= 95 || strongestLabel.Contains("知", StringComparison.Ordinal))
        {
            return "謀議を担う若手の旗頭";
        }

        if (record.Politics >= 95)
        {
            return "政務を預かる一門の柱";
        }

        if (record.War >= 95)
        {
            return "先陣を任される猛将";
        }

        if (record.Charm >= 95)
        {
            return "諸将を束ねる調停役";
        }

        return "旧臣の推挙を受けた新鋭";
    }
    private static string BuildRelationSentence(string relation)
    {
        var clean = relation.Trim().TrimEnd('。');
        var optional = string.Empty;
        const string optionalMarker = "。補足（必要なら短く）:";
        var optionalIndex = clean.IndexOf(optionalMarker, StringComparison.Ordinal);
        if (optionalIndex >= 0)
        {
            optional = clean[(optionalIndex + optionalMarker.Length)..].Trim();
            clean = clean[..optionalIndex].Trim();
        }
        clean = clean.Replace("主軸:", string.Empty, StringComparison.Ordinal).Trim();
        if (clean.Contains("姓・一門を中心に描く", StringComparison.Ordinal))
        {
            clean = "姓・一門の名誉";
        }

        if (string.IsNullOrWhiteSpace(clean))
        {
            clean = "同世代の諸将との競争";
        }

        var patterns = new[]
        {
            $"{clean}を重んじ、後に軍中の信を得た。",
            $"{clean}をめぐる諍いから、名を広めたと伝わる。",
            $"{clean}を支えに、敗戦後も失脚を免れた。",
            $"{clean}を通じて推挙され、重用されたという。"
        };

        var result = patterns[Random.Shared.Next(patterns.Length)];
        if (!string.IsNullOrWhiteSpace(optional) && Random.Shared.Next(100) < 35)
        {
            result = $"{result.TrimEnd('。')}。なお、{optional}。";
        }

        return result;
    }
    private static BiographySeed CreateSeed(OfficerRecord record, string faceName)
    {
        var personalities = new[]
        {
            "寡黙で観察眼に優れる", "誇り高く退くことを嫌う", "柔和ながら執念深い", "冷静で情に厚い",
            "大胆で勝機に敏い", "礼を重んじるが反骨もある", "飄々として腹を読ませない", "若くして老成した"
        };
        var faceAuras = new[]
        {
            "涼やかな眼差し", "凛とした横顔", "影を含む微笑", "近寄りがたい気品",
            "人を試すような眼", "張りつめた気配", "月影を思わせる静けさ", "戦場に映える気迫"
        };
        var relationships = new[]
        {
            "旧主への義理", "同門の将との競い合い", "若い主君との信頼", "宿敵との和解",
            "義兄弟との誓い", "一門内の序列争い", "民を守るための諍い", "無名の兵との約束"
        };
        var achievements = new[]
        {
            "霧深い渡河戦で伏兵を破った", "疫に沈む城を治め民心を取り戻した", "敗残兵をまとめて一郡を守り抜いた",
            "敵将三人を説き伏せ血戦を避けた", "山道を拓いて奇襲の道を作った", "夜襲を読んで本陣を救った",
            "小城の守備を志願し大軍を足止めした", "政争で孤立した旧臣を救った"
        };
        var flaws = new[]
        {
            "情に流されやすい", "己の策を譲らない", "勝つまで退かない", "孤独を好みすぎる",
            "敵にも礼を尽くしすぎる", "名声を重んじすぎる", "沈黙が誤解を招く", "身内に甘い"
        };
        var motifs = new[]
        {
            "白い羽", "細雨の音", "折れぬ矢", "月影", "黒衣", "山桜", "古琴の音", "燃え残る灯"
        };
        var tones = new[]
        {
            "静かな伝説調", "軍記物調", "少し苦みのある筆致", "気高い人物評", "戦功中心", "人間関係中心"
        };

        return new BiographySeed(
            Pick(personalities),
            InferFaceAura(faceName, Pick(faceAuras)),
            Pick(relationships),
            Pick(achievements),
            Pick(flaws),
            Pick(motifs),
            Pick(tones));
    }
    private static string InferFaceAura(string faceName, string fallback)
    {
        if (string.IsNullOrWhiteSpace(faceName))
        {
            return fallback;
        }

        var lower = faceName.ToLowerInvariant();
        if (lower.Contains("dark") || lower.Contains("black") || lower.Contains("kuro"))
        {
            return "影を含む凛々しさ";
        }

        if (lower.Contains("sakura") || lower.Contains("pink"))
        {
            return "花のような華やぎ";
        }

        if (lower.Contains("snow") || lower.Contains("white") || lower.Contains("shiro"))
        {
            return "雪を思わせる静けさ";
        }

        return fallback;
    }

    private static string BuildWorldContext(OfficerRecord record, IEnumerable<OfficerRecord>? allRecords)
    {
        var records = allRecords?.Where(x => x.IsUsed).ToList() ?? new List<OfficerRecord>();
        if (records.Count == 0)
        {
            return "新武将群の関係は未詳。近い世代との競争や旧臣の推挙を補ってよい。";
        }

        var sameFamily = records
            .Where(x => !ReferenceEquals(x, record) && !string.IsNullOrWhiteSpace(record.FamilyName) && x.FamilyName == record.FamilyName)
            .Select(x => x.DisplayName)
            .Take(5)
            .ToList();
        var nearAge = records
            .Where(x => !ReferenceEquals(x, record))
            .OrderBy(x => Math.Abs(x.BirthYear - record.BirthYear))
            .ThenBy(x => Math.Abs(x.RecordIndex - record.RecordIndex))
            .Select(x => x.DisplayName)
            .Take(4)
            .ToList();
        var highCharm = records
            .Where(x => !ReferenceEquals(x, record))
            .OrderByDescending(x => x.Charm)
            .Select(x => x.DisplayName)
            .Take(3)
            .ToList();

        var parts = new List<string>();
        if (sameFamily.Count >= 3)
        {
            parts.Add($"同姓の将が多い。{record.FamilyName}四天王、十本刀、一門の柱、五杖、門下、反対派、序列争いなどから必要に応じて一つだけ使える");
        }
        else if (sameFamily.Count > 0)
        {
            parts.Add($"同族候補: {string.Join("、", sameFamily)}");
        }

        if (nearAge.Count > 0)
        {
            parts.Add($"近い世代: {string.Join("、", nearAge)}");
        }

        if (highCharm.Count > 0)
        {
            parts.Add($"推挙者・調停役候補: {string.Join("、", highCharm)}");
        }

        return parts.Count == 0 ? "新武将群の内部で親愛、反目、推挙を自然に補う" : string.Join("。", parts);
    }
    private static string BuildRelationshipText(OfficerRecord record, string fallback, IEnumerable<OfficerRecord>? allRecords)
    {
        var records = allRecords?.Where(x => x.IsUsed).ToList() ?? new List<OfficerRecord>();
        var parts = new List<string>();

        AddRelation(parts, records, record.FatherId, "父祖の家名", name => $"{name}の家名");
        AddRelation(parts, records, record.SpouseId, "伴侶との盟約", name => $"{name}との盟約");
        AddRelation(parts, records, record.SwornSiblingId, "義兄弟との誓い", name => $"{name}との誓い");
        AddRelation(parts, records, record.RelationId1, "旧縁との因縁", name => $"{name}との旧縁");

        var motherParts = new List<string>();
        AddRelation(motherParts, records, record.MotherId, "母方の縁", name => $"{name}との母方の縁");

        if (parts.Count == 0 && motherParts.Count == 0)
        {
            return string.IsNullOrWhiteSpace(fallback)
                ? "主軸: 姓・一門を中心に描く"
                : $"主軸: 姓・一門を中心に描く。補足（必要なら短く）: {fallback}";
        }

        var primary = parts.Count == 0 ? "姓・一門を中心に描く" : string.Join("、", parts);
        return motherParts.Count == 0
            ? $"主軸: {primary}"
            : $"主軸: {primary}。補足（必要なら短く）: {string.Join("、", motherParts)}";

        static void AddRelation(List<string> target, IEnumerable<OfficerRecord> records, int id, string generic, Func<string, string> named)
        {
            if (id == 0)
            {
                return;
            }

            var name = ResolveOfficerName(records, id);
            target.Add(string.IsNullOrWhiteSpace(name) ? generic : named(name));
        }
    }

    private static string? ResolveOfficerName(IEnumerable<OfficerRecord> records, int id)
    {
        if (id == 0)
        {
            return null;
        }

        var record = records.FirstOrDefault(x => x.Id == id);
        return record is null || string.IsNullOrWhiteSpace(record.DisplayName) ? null : record.DisplayName;
    }

    private static string BuildLifeProfile(OfficerRecord record)
    {
        if (record.BirthYear == 0 || record.DeathYear == 0)
        {
            return "時代不詳";
        }

        return record.LifeSpan >= 80 ? "長命の士" : record.LifeSpan <= 35 ? "短く鮮烈な生涯" : "乱世を長く渡った士";
    }

    private static string BuildStatProfile(OfficerRecord record)
    {
        var stats = new[]
        {
            ("統率", (int)record.Leadership),
            ("武勇", (int)record.War),
            ("智謀", (int)record.Intelligence),
            ("政務", (int)record.Politics),
            ("人望", (int)record.Charm)
        };

        return string.Join("、", stats.Select(x => $"{x.Item1}は{RankStat(x.Item2)}"));
    }

    private static string RankStat(int value)
    {
        return value >= 95 ? "卓越" : value >= 85 ? "高い" : value >= 70 ? "堅実" : "控えめ";
    }

    private static string NaturalizeLookupText(string value, string unknownLabel)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return unknownLabel;
        }

        var parts = value
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => Regex.IsMatch(x, @"^#\d+$") ? unknownLabel : x)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct()
            .ToList();

        return parts.Count == 0 ? unknownLabel : string.Join("、", parts);
    }

    private static (string Label, int Value) StrongestStat(OfficerRecord record)
    {
        var stats = new (string Label, int Value)[]
        {
            ("統率", record.Leadership),
            ("武勇", record.War),
            ("智謀", record.Intelligence),
            ("政務", record.Politics),
            ("人徳", record.Charm)
        };

        return stats.OrderByDescending(x => x.Value).First();
    }

    private static string NormalizeBiography(string value, string faceName, string recordName)
    {
        var text = value.Trim()
            .Replace("```", string.Empty)
            .Replace("\r", " ")
            .Replace("\n", " ");

        foreach (var prefix in new[] { "列伝:", "列伝：", "本文:", "本文：" })
        {
            if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                text = text[prefix.Length..].Trim();
            }
        }

        text = ScrubInternalTokens(text, faceName, recordName);
        while (text.Contains("  ", StringComparison.Ordinal))
        {
            text = text.Replace("  ", " ");
        }

        text = text.Trim('"', '「', '」', '『', '』', ' ', '　');
        if (text.Length <= MaxBiographyChars)
        {
            return text;
        }

        var truncated = text[..Math.Max(1, MaxBiographyChars - 1)].TrimEnd('、', '，', ' ', '　');
        return truncated.EndsWith('。') ? truncated : truncated + "。";
    }

    private static string ScrubInternalTokens(string text, string faceName, string recordName)
    {
        var result = text;
        if (!string.IsNullOrWhiteSpace(faceName))
        {
            result = result.Replace(faceName, "その面影", StringComparison.OrdinalIgnoreCase);
        }

        result = Regex.Replace(result, @"父\s*ID\s*\d+(?:の家名)?", "父祖の家名");
        result = Regex.Replace(result, @"母\s*ID\s*\d+(?:の縁)?", "母方の縁");
        result = Regex.Replace(result, @"配偶者\s*ID\s*\d+(?:との盟約)?", "伴侶との盟約");
        result = Regex.Replace(result, @"義兄弟\s*ID\s*\d+(?:との誓い)?", "義兄弟との誓い");
        result = Regex.Replace(result, @"関係\s*ID\s*\d+(?:との因縁)?", "旧縁との因縁");
        result = Regex.Replace(result, @"ID\s*\d+", "縁者");
        result = Regex.Replace(result, @"#\d+", "");
        result = Regex.Replace(result, @"したを成し", "した");
        result = Regex.Replace(result, @"ったを成し", "った");
        result = Regex.Replace(result, @"ないな気性", "ない気性");
        result = Regex.Replace(result, @"\b[A-Za-z][A-Za-z_]*\d+\b", "");
        result = Regex.Replace(result, @"\s+", " ");
        result = result.Replace("を帯びたその面影の面影", "を帯びた面影", StringComparison.Ordinal);
        result = result.Replace("その面影の面影", "その面影", StringComparison.Ordinal);
        return result.Trim();
    }

    private static int ParseTimeoutSeconds(string? value)
    {
        return int.TryParse(value, out var seconds) && seconds > 0
            ? Math.Min(seconds, 600)
            : 120;
    }

    private static IReadOnlyList<string> SplitArguments(string value)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        foreach (var ch in value)
        {
            if (ch == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (char.IsWhiteSpace(ch) && !inQuotes)
            {
                if (current.Length > 0)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }
            }
            else
            {
                current.Append(ch);
            }
        }

        if (current.Length > 0)
        {
            result.Add(current.ToString());
        }

        return result;
    }

    private static string Pick(IReadOnlyList<string> values) => values[Random.Shared.Next(values.Count)];

    private sealed record BiographySeed(
        string Personality,
        string FaceAura,
        string Relationship,
        string Achievement,
        string Flaw,
        string Motif,
        string Tone);
}