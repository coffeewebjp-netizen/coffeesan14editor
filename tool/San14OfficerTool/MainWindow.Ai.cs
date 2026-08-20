using System.Text;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using WpfClipboard = System.Windows.Clipboard;
using WpfMessageBox = System.Windows.MessageBox;
using San14OfficerTool.Models;
using San14OfficerTool.Services;
using WinForms = System.Windows.Forms;

namespace San14OfficerTool;

public partial class MainWindow
{
    private async void RandomFamily_Click(object sender, RoutedEventArgs e) => await GenerateRandomNameAsync(NameGenerationMode.FamilyOnly);

    private async void RandomGiven_Click(object sender, RoutedEventArgs e) => await GenerateRandomNameAsync(NameGenerationMode.GivenOnly);

    private async void AiGiven_Click(object sender, RoutedEventArgs e) => await GenerateRandomNameAsync(NameGenerationMode.AiGivenOnly);

    private async void AiName_Click(object sender, RoutedEventArgs e) => await GenerateRandomNameAsync(NameGenerationMode.AiFull);

    private async void RandomName_Click(object sender, RoutedEventArgs e) => await GenerateRandomNameAsync(NameGenerationMode.Full);

    private async Task GenerateRandomNameAsync(NameGenerationMode mode)
    {
        try
        {
            var record = SelectedRecord;
            if (record is null)
            {
                return;
            }

            var previousName = record.DisplayName;
            var modeText = mode switch
            {
                NameGenerationMode.FamilyOnly => "family name",
                NameGenerationMode.GivenOnly => "given name",
                NameGenerationMode.AiGivenOnly => "AI given name",
                NameGenerationMode.AiFull => "AI full name",
                _ => "full name"
            };
            var faceName = _faceStore.GetName(record.AddFaceSlot);
            var faceImagePath = ExportFacePreviewPng(record);
            var prompt = PrepareNamePrompt(record, faceImagePath, mode);
            _aiSettings = ReadAiSettingsFromUi();
            UpdateAiTargetText();
            var generationTarget = mode is NameGenerationMode.AiGivenOnly or NameGenerationMode.AiFull
                ? AiAgentProcessRunner.DescribeTarget(_aiSettings)
                : "local generator";
            SetBusy(true, $"Running {modeText} generation for {previousName} via {generationTarget}...");

            var generated = await _aiNameService.GenerateAsync(record, faceName, _store.Records, faceImagePath, mode, prompt, _aiSettings);
            record.FamilyName = generated.FamilyName;
            record.GivenName = generated.GivenName;
            ApplyReading(record, generated.Reading);

            OfficerGrid.Items.Refresh();
            SetBusy(false, $"Completed {modeText}: {previousName} -> {record.DisplayName} ({record.Reading}) via {_aiNameService.LastGenerationSource}. Save to write it to disk.");
        }
        catch (Exception ex)
        {
            SetBusy(false);
            ShowError(ex);
        }
    }

    private void BuildNamePrompt_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var record = SelectedRecord;
            if (record is null)
            {
                return;
            }

            var faceImagePath = ExportFacePreviewPng(record);
            NamePromptBox.Text = _aiNameService.BuildPrompt(record, _store.Records, faceImagePath, _lastNamePromptMode);
            SetStatus($"Built name prompt for {record.DisplayName} ({_lastNamePromptMode}).");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void CopyNamePrompt_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(NamePromptBox.Text))
        {
            WpfClipboard.SetText(NamePromptBox.Text);
            SetStatus("Name prompt copied to WpfClipboard.");
        }
    }

    private string PrepareNamePrompt(OfficerRecord record, string? faceImagePath, NameGenerationMode mode)
    {
        var modeChanged = _lastNamePromptMode != mode;
        _lastNamePromptMode = mode;
        if (modeChanged || string.IsNullOrWhiteSpace(NamePromptBox.Text))
        {
            NamePromptBox.Text = _aiNameService.BuildPrompt(record, _store.Records, faceImagePath, mode);
        }

        return NamePromptBox.Text;
    }

    private void SaveAiSettings_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _aiSettings = ReadAiSettingsFromUi();
            AiGenerationSettingsStore.Save(_aiSettings);
            UpdateAiTargetText();
            SetStatus($"Saved AI settings: {AiGenerationSettingsStore.SettingsPath}");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void ResetAiSettings_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _aiSettings = AiGenerationSettings.CreateDefault();
            AiGenerationSettingsStore.Save(_aiSettings);
            ApplyAiSettingsToUi();
            SetStatus("Reset AI settings to codex-spark preset.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void ApplyAiSettingsToUi()
    {
        AiCommandTextBox.Text = _aiSettings.Command;
        AiModelTextBox.Text = _aiSettings.Model;
        AiTimeoutTextBox.Text = _aiSettings.TimeoutSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        AiArgumentsTextBox.Text = _aiSettings.Arguments;
        UpdateAiTargetText();
    }

    private AiGenerationSettings ReadAiSettingsFromUi()
    {
        var timeout = int.TryParse(AiTimeoutTextBox.Text, out var parsedTimeout) ? parsedTimeout : 180;
        return AiGenerationSettingsStore.Normalize(new AiGenerationSettings
        {
            Command = AiCommandTextBox.Text,
            Model = AiModelTextBox.Text,
            TimeoutSeconds = timeout,
            Arguments = AiArgumentsTextBox.Text
        });
    }

    private void UpdateAiTargetText()
    {
        AiTargetText.Text = AiAgentProcessRunner.DescribeTarget(_aiSettings) +
            $"\nSettings: {AiGenerationSettingsStore.SettingsPath}";
    }

    private async void GenerateBio_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var record = SelectedRecord;
            if (record is null)
            {
                return;
            }

            var faceName = _faceStore.GetName(record.AddFaceSlot);
            var faceImagePath = ExportFacePreviewPng(record);
            PromptBox.Text = _aiBiographyService.BuildPrompt(record, faceName, _store.Records, faceImagePath);
            _aiSettings = ReadAiSettingsFromUi();
            UpdateAiTargetText();
            SetBusy(true, $"Running biography generation for {record.DisplayName} via {AiAgentProcessRunner.DescribeTarget(_aiSettings)}...");
            record.Biography = await _aiBiographyService.GenerateAsync(record, faceName, _store.Records, faceImagePath, _aiSettings);
            SetBusy(false, $"Completed biography for {record.DisplayName} via {_aiBiographyService.LastGenerationSource}.");
        }
        catch (Exception ex)
        {
            SetBusy(false);
            ShowError(ex);
        }
    }

    private void CopyPrompt_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(PromptBox.Text))
        {
            WpfClipboard.SetText(PromptBox.Text);
            SetStatus("Prompt copied to WpfClipboard.");
        }
    }
}
