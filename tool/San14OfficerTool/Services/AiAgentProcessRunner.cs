using System.Diagnostics;
using System.Text;

namespace San14OfficerTool.Services;

internal sealed record AiAgentRunResult(string Output, string Source, string TargetDescription);

internal static class AiAgentProcessRunner
{
    private const string CodexSparkCommand = "codex-spark";

    public static async Task<AiAgentRunResult?> RunAsync(
        string prompt,
        string? faceImagePath,
        string outputPrefix,
        AiGenerationSettings? settings,
        CancellationToken cancellationToken = default)
    {
        var options = BuildOptions(settings);
        if (string.IsNullOrWhiteSpace(options.Command))
        {
            return null;
        }

        var tempRoot = Path.Combine(Path.GetTempPath(), "San14OfficerTool", "aiagent");
        Directory.CreateDirectory(tempRoot);

        var safePrefix = MakeSafePrefix(outputPrefix);
        var id = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
        var promptPath = Path.Combine(tempRoot, $"{safePrefix}_prompt_{id}.txt");
        var outputPath = Path.Combine(tempRoot, $"{safePrefix}_output_{id}.txt");
        await File.WriteAllTextAsync(promptPath, prompt, Encoding.UTF8, cancellationToken);

        var replacements = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["promptFile"] = promptPath,
            ["outputFile"] = outputPath,
            ["imageFile"] = faceImagePath ?? string.Empty,
            ["imageDir"] = string.IsNullOrWhiteSpace(faceImagePath) ? tempRoot : Path.GetDirectoryName(faceImagePath) ?? tempRoot,
            ["workingDir"] = tempRoot,
            ["model"] = options.Model
        };

        var usesStdin = string.IsNullOrWhiteSpace(options.Arguments);
        var command = options.Command;
        var arguments = usesStdin
            ? new List<string>()
            : SplitCommandLine(ApplyTemplate(options.Arguments, replacements));
        if (IsCodexSpark(command))
        {
            command = ResolveCodexExecutable();
            arguments = EnsureCodexExecArguments(arguments, options.Model);
        }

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
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = tempRoot
        };
        process.StartInfo.Environment["PYTHONIOENCODING"] = "utf-8";
        process.StartInfo.Environment["LC_ALL"] = "C.UTF-8";
        process.StartInfo.Environment["LANG"] = "C.UTF-8";

        foreach (var argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        try
        {
            if (!process.Start())
            {
                return null;
            }

            var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

            if (usesStdin)
            {
                await process.StandardInput.WriteAsync(prompt);
                process.StandardInput.Close();
            }

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(options.TimeoutSeconds));
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
            await process.WaitForExitAsync(linked.Token);
            var stdout = await stdoutTask;
            _ = await stderrTask;

            var output = await ReadOutputAsync(outputPath, stdout, cancellationToken);
            if (process.ExitCode == 0 && !string.IsNullOrWhiteSpace(output))
            {
                var source = IsCodexSpark(options.Command) ? "codex-spark preset" : "AIAGENT command";
                return new AiAgentRunResult(output, source, DescribeTarget(options));
            }

            return null;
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
                // Generation can safely fall back when process cleanup itself fails.
            }

            return null;
        }
    }

    public static string DescribeTarget(AiGenerationSettings? settings)
    {
        var options = BuildOptions(settings);
        if (string.IsNullOrWhiteSpace(options.Command))
        {
            var endpoint = Environment.GetEnvironmentVariable("SAN14_AI_ENDPOINT");
            var model = Environment.GetEnvironmentVariable("SAN14_AI_MODEL") ?? "gpt-4.1-mini";
            return string.IsNullOrWhiteSpace(endpoint)
                ? "AI Target: offline fallback"
                : $"AI Target: endpoint {endpoint} / model {model}";
        }

        return IsCodexSpark(options.Command)
            ? $"AI Target: codex-spark -> Codex CLI / model {options.Model}"
            : $"AI Target: {options.Command} / model {options.Model}";
    }

    private static AiGenerationSettings BuildOptions(AiGenerationSettings? settings)
    {
        if (settings is not null)
        {
            return AiGenerationSettingsStore.Normalize(new AiGenerationSettings
            {
                Command = settings.Command,
                Arguments = settings.Arguments,
                Model = settings.Model,
                TimeoutSeconds = settings.TimeoutSeconds
            });
        }

        var command = Environment.GetEnvironmentVariable("SAN14_AI_AGENT_COMMAND");
        if (string.IsNullOrWhiteSpace(command))
        {
            return new AiGenerationSettings
            {
                Command = string.Empty,
                Arguments = string.Empty,
                Model = Environment.GetEnvironmentVariable("SAN14_AI_MODEL") ?? AiGenerationSettings.DefaultModel,
                TimeoutSeconds = ParseTimeoutSeconds(Environment.GetEnvironmentVariable("SAN14_AI_AGENT_TIMEOUT_SEC"))
            };
        }

        return AiGenerationSettingsStore.Normalize(new AiGenerationSettings
        {
            Command = command,
            Arguments = Environment.GetEnvironmentVariable("SAN14_AI_AGENT_ARGS") ?? string.Empty,
            Model = Environment.GetEnvironmentVariable("SAN14_AI_MODEL") ?? AiGenerationSettings.DefaultModel,
            TimeoutSeconds = ParseTimeoutSeconds(Environment.GetEnvironmentVariable("SAN14_AI_AGENT_TIMEOUT_SEC"))
        });
    }

    private static async Task<string?> ReadOutputAsync(
        string outputPath,
        string stdout,
        CancellationToken cancellationToken)
    {
        if (File.Exists(outputPath))
        {
            var bytes = await File.ReadAllBytesAsync(outputPath, cancellationToken);
            var output = DecodeOutputBytes(bytes);
            if (!string.IsNullOrWhiteSpace(output))
            {
                return output;
            }
        }

        return string.IsNullOrWhiteSpace(stdout) ? null : RepairMojibake(stdout);
    }

    private static string DecodeOutputBytes(byte[] bytes)
    {
        try
        {
            return RepairMojibake(new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes));
        }
        catch (DecoderFallbackException)
        {
            return RepairMojibake(TryDecodeCodePage(bytes, 932) ?? Encoding.Default.GetString(bytes));
        }
    }

    private static string? TryDecodeCodePage(byte[] bytes, int codePage)
    {
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(codePage).GetString(bytes);
        }
        catch
        {
            return null;
        }
    }

    private static string RepairMojibake(string value)
    {
        var text = value.Trim('\uFEFF').Trim();
        if (!LooksLikeUtf8ReadAsShiftJis(text))
        {
            return text;
        }

        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            var bytes = Encoding.GetEncoding(932).GetBytes(text);
            var repaired = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes).Trim('\uFEFF').Trim();
            return MojibakeScore(repaired) < MojibakeScore(text) ? repaired : text;
        }
        catch
        {
            return text;
        }
    }

    private static bool LooksLikeUtf8ReadAsShiftJis(string text)
    {
        return MojibakeScore(text) >= Math.Max(2, text.Length / 25);
    }

    private static int MojibakeScore(string text)
    {
        var markers = new[] { '縺', '繧', '譁', '荳', '螟', '蜷', '逕', '隱', '鬘', '邵', '菴', '髯' };
        return text.Count(ch => markers.Contains(ch));
    }

    private static string ApplyTemplate(string template, IReadOnlyDictionary<string, string> replacements)
    {
        var result = template;
        foreach (var (key, value) in replacements)
        {
            result = result.Replace("{" + key + "}", value, StringComparison.OrdinalIgnoreCase);
        }

        return result;
    }

    private static List<string> EnsureCodexExecArguments(IReadOnlyList<string> arguments, string model)
    {
        var result = arguments.Count > 0
            && string.Equals(arguments[0], "exec", StringComparison.OrdinalIgnoreCase)
                ? arguments.ToList()
                : ["exec", .. arguments];

        if (!HasCodexModelArgument(result))
        {
            result.Insert(1, model);
            result.Insert(1, "-m");
        }

        return result;
    }

    private static bool HasCodexModelArgument(IReadOnlyList<string> arguments)
    {
        return arguments.Any(argument =>
            string.Equals(argument, "-m", StringComparison.OrdinalIgnoreCase)
            || string.Equals(argument, "--model", StringComparison.OrdinalIgnoreCase)
            || argument.StartsWith("--model=", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsCodexSpark(string command)
    {
        return string.Equals(command, CodexSparkCommand, StringComparison.OrdinalIgnoreCase);
    }

    private static string ResolveCodexExecutable()
    {
        var configuredPath = TryReadCodexCliPathFromConfig();
        if (configuredPath is not null)
        {
            return configuredPath;
        }

        var pathValue = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var directory in pathValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var candidate = Path.Combine(directory, "codex.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return "codex";
    }

    private static string? TryReadCodexCliPathFromConfig()
    {
        var configPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".codex",
            "config.toml");
        if (!File.Exists(configPath))
        {
            return null;
        }

        foreach (var line in File.ReadLines(configPath))
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("CODEX_CLI_PATH", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var separatorIndex = trimmed.IndexOf('=');
            if (separatorIndex < 0)
            {
                continue;
            }

            var value = trimmed[(separatorIndex + 1)..].Trim().Trim('"', '\'');
            if (File.Exists(value))
            {
                return value;
            }
        }

        return null;
    }

    private static IReadOnlyList<string> SplitCommandLine(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var arguments = new List<string>();
        var builder = new StringBuilder();
        var inQuotes = false;
        foreach (var character in text)
        {
            if (character == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (char.IsWhiteSpace(character) && !inQuotes)
            {
                if (builder.Length > 0)
                {
                    arguments.Add(builder.ToString());
                    builder.Clear();
                }

                continue;
            }

            builder.Append(character);
        }

        if (builder.Length > 0)
        {
            arguments.Add(builder.ToString());
        }

        return arguments;
    }

    private static string MakeSafePrefix(string value)
    {
        var safe = new string(value.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray()).Trim('_');
        return string.IsNullOrWhiteSpace(safe) ? "ai" : safe;
    }

    private static int ParseTimeoutSeconds(string? value)
    {
        return int.TryParse(value, out var seconds) && seconds is >= 5 and <= 600
            ? seconds
            : 180;
    }
}
