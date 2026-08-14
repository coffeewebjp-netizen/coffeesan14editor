using System.Text.Json;

namespace San14OfficerTool.Services;

internal sealed class AiGenerationSettings
{
    public const string DefaultCommand = "codex-spark";
    public const string DefaultModel = "gpt-5.3-codex-spark";
    public const string DefaultArguments = "exec --full-auto -C \"{workingDir}\" --add-dir \"{workingDir}\" --add-dir \"{imageDir}\" --skip-git-repo-check \"You are codex-spark for San14OfficerTool. Read the prompt file at {promptFile}. If an image file is provided at {imageFile}, use it as visual context. Write only the final result to {outputFile} as UTF-8 text.\"";
    public const string LegacyDefaultArguments = "exec --full-auto -C \"{workingDir}\" --add-dir \"{workingDir}\" --add-dir \"{imageDir}\" --skip-git-repo-check \"You are codex-spark for San14OfficerTool. Read the prompt file at {promptFile}. If an image file is provided at {imageFile}, use it as visual context. Write only the final result to {outputFile}.\"";

    public string Command { get; set; } = DefaultCommand;

    public string Arguments { get; set; } = DefaultArguments;

    public string Model { get; set; } = DefaultModel;

    public int TimeoutSeconds { get; set; } = 180;

    public static AiGenerationSettings CreateDefault() => new();
}

internal static class AiGenerationSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "San14OfficerTool",
        "ai-settings.json");

    public static AiGenerationSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return AiGenerationSettings.CreateDefault();
            }

            var settings = JsonSerializer.Deserialize<AiGenerationSettings>(File.ReadAllText(SettingsPath));
            return Normalize(settings);
        }
        catch
        {
            return AiGenerationSettings.CreateDefault();
        }
    }

    public static void Save(AiGenerationSettings settings)
    {
        var normalized = Normalize(settings);
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(normalized, JsonOptions));
    }

    public static AiGenerationSettings Normalize(AiGenerationSettings? settings)
    {
        settings ??= AiGenerationSettings.CreateDefault();
        settings.Command = string.IsNullOrWhiteSpace(settings.Command)
            ? AiGenerationSettings.DefaultCommand
            : settings.Command.Trim();
        settings.Arguments = string.IsNullOrWhiteSpace(settings.Arguments)
            ? AiGenerationSettings.DefaultArguments
            : settings.Arguments.Trim();
        if (string.Equals(settings.Arguments, AiGenerationSettings.LegacyDefaultArguments, StringComparison.Ordinal))
        {
            settings.Arguments = AiGenerationSettings.DefaultArguments;
        }

        settings.Model = string.IsNullOrWhiteSpace(settings.Model)
            ? AiGenerationSettings.DefaultModel
            : settings.Model.Trim();
        settings.TimeoutSeconds = settings.TimeoutSeconds is >= 5 and <= 600
            ? settings.TimeoutSeconds
            : 180;
        return settings;
    }
}
