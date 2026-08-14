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

public partial class MainWindow : Window
{
    private readonly San14DataStore _store = new();
    private readonly FaceStore _faceStore = new();
    private readonly Dictionary<int, BitmapSource?> _officerRowFaceCache = new();
    private readonly BackupService _backupService = new();
    private readonly BankService _bankService = new();
    private readonly AiBiographyService _aiBiographyService = new();
    private readonly AiNameService _aiNameService = new();
    private AiGenerationSettings _aiSettings = AiGenerationSettingsStore.Load();
    private static readonly UTF8Encoding CsvEncoding = new(encoderShouldEmitUTF8Identifier: true);
    private NameGenerationMode _lastNamePromptMode = NameGenerationMode.AiFull;
    private bool _suppressDeckTabSelection;
    private string? _currentBankPath;
    private string? _gameDataPath;
    private byte[]? _deckBaselineBytes;
    private ICollectionView? _officerView;

    public IReadOnlyList<string> FilterColumns { get; } = new[]
    {
        "Record #", "SET", "Used", "ID", "Name", "Family", "Given", "Yomi", "FaceId", "FaceSlot", "FaceNo", "Sex", "Birth", "Death",
        "Lead", "War", "Int", "Pol", "Cha", "Traits", "Tactics", "Formation", "Doctrine", "Policy",
        "Policy Lv", "Voice", "Relations", "Bio"
    };

    public ObservableCollection<OfficerFilter> ActiveFilters { get; } = new();

    public IReadOnlyList<LookupOption> GenderOptions { get; } = San14Lookup.GenderOptions();

    public IReadOnlyList<LookupOption> VoiceToneOptions { get; } = San14Lookup.VoiceToneOptions();

    public IReadOnlyList<LookupOption> TraitOptions { get; } = San14Lookup.TraitOptions();

    public IReadOnlyList<LookupOption> TacticOptions { get; } = San14Lookup.TacticOptions();

    public IReadOnlyList<LookupOption> DoctrineOptions { get; } = San14Lookup.DoctrineOptions();

    public IReadOnlyList<LookupOption> PolicyOptions { get; } = San14Lookup.PolicyOptions();

    public IReadOnlyList<LookupOption> FormationOptions { get; } = San14Lookup.FormationBitOptions();

    public MainWindow()
    {
        InitializeComponent();
        SetupOfficerView();
    }

    private OfficerRecord? SelectedRecord => OfficerGrid.SelectedItem as OfficerRecord;

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        RefreshBackups();
        RefreshBanks();
        ApplyAiSettingsToUi();
        LoadDefault(openOriginalDeck: true);
    }

    private void LoadDefault_Click(object sender, RoutedEventArgs e) => LoadDefault(openOriginalDeck: false);

    private void GameData_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_gameDataPath) && File.Exists(_gameDataPath))
        {
            LoadData(_gameDataPath);
            return;
        }

        LoadDefault(openOriginalDeck: false);
    }

    private void OpenData_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open editdataex.s14",
            Filter = "San14 edit data|editdataex.s14|San14 files|*.s14|All files|*.*"
        };

        if (dialog.ShowDialog(this) == true)
        {
            LoadData(dialog.FileName);
        }
    }

    private void OpenFaces_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new WinForms.FolderBrowserDialog
        {
            Description = "Select SAN14 ADD_FACE folder",
            UseDescriptionForTitle = true
        };

        if (dialog.ShowDialog() == WinForms.DialogResult.OK)
        {
            LoadFaces(dialog.SelectedPath);
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e) => SaveCurrentDeck_Click(sender, e);

    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (BackupCombo.SelectedItem is not string backupDir)
            {
                SetStatus("Select a backup first.");
                return;
            }

            var result = WpfMessageBox.Show(
                this,
                $"Restore this backup?\n{backupDir}",
                "Restore backup",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            _backupService.Restore(backupDir);
            if (_store.EditDataPath is not null && File.Exists(_store.EditDataPath))
            {
                LoadData(_store.EditDataPath);
            }

            SetStatus($"Restored: {backupDir}");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void RefreshBackups_Click(object sender, RoutedEventArgs e) => RefreshBackups();

    private void RefreshBanks_Click(object sender, RoutedEventArgs e) => RefreshBanks();

    private void SaveBank_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_store.Records.Count == 0)
            {
                SetStatus("No records are loaded.");
                return;
            }

            if (!ValidateUniqueOfficerNames("save this deck")) return;
            if (!ConfirmDuplicateFaceIds("save this deck")) return;

            var used = _store.Records.Count(x => x.IsUsed);
            var requestedName = string.IsNullOrWhiteSpace(BankNameTextBox.Text)
                ? BankService.DefaultBankName(used)
                : BankNameTextBox.Text;
            var bankPath = _bankService.GetBankPath(requestedName);
            if (File.Exists(bankPath))
            {
                var result = WpfMessageBox.Show(
                    this,
                    $"Overwrite existing bank?{Environment.NewLine}{bankPath}",
                    "Save officer bank",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (result != MessageBoxResult.Yes)
                {
                    return;
                }
            }

            var normalizedYomi = NormalizeAllReadings();
            var savedBytes = _store.ToBytes();
            var path = _bankService.SaveBank(requestedName, savedBytes);
            _deckBaselineBytes = savedBytes.ToArray();
            _currentBankPath = path;
            BankNameTextBox.Text = Path.GetFileNameWithoutExtension(path);
            RefreshBanks(path);
            SetStatus($"Saved bank {Path.GetFileName(path)} with {used}/{San14Constants.RecordCount} used records. Normalized yomi: {normalizedYomi}. {path}");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void LoadBank_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var bank = SelectedBank();
            if (bank is null)
            {
                SetStatus("Select a bank first.");
                return;
            }

            var bytes = _bankService.LoadBank(bank);
            LoadDeckBytes(bytes);
            _currentBankPath = bank.Path;
            RefreshBanks(bank.Path);
            RefreshRecordView($"Loaded bank {bank.Name} into the editor. Press Save or Apply Bank to write it to the game data.");
            BankNameTextBox.Text = bank.Name;
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void ApplyBank_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var bank = SelectedBank();
            if (bank is null)
            {
                SetStatus("Select a bank first.");
                return;
            }

            if (_store.EditDataPath is null)
            {
                SetStatus("Load editdataex.s14 before applying a bank.");
                return;
            }

            var message = $@"Apply this bank to the current game data?

Bank: {bank.Name}
Target: {_store.EditDataPath}

A backup will be created first.";
            var result = WpfMessageBox.Show(
                this,
                message,
                "Apply officer bank",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            var relatedHp = Path.Combine(Path.GetDirectoryName(_store.EditDataPath)!, "edithpdataex.s14");
            var backup = _backupService.CreateBackup(new[] { _store.EditDataPath, relatedHp }, "before_bank_switch");
            var bytes = _bankService.LoadBank(bank);
            LoadDeckBytes(bytes);
            _currentBankPath = bank.Path;
            _store.Save();
            RefreshBackups();
            RefreshRecordView($"Applied bank {bank.Name}. Backup: {backup}");
            BankNameTextBox.Text = bank.Name;
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void LoadDeckBytes(byte[] bytes)
    {
        _store.LoadBankBytes(bytes);
        _deckBaselineBytes = bytes.ToArray();
    }

    private bool HasUnsavedDeckChanges()
    {
        if (_deckBaselineBytes is null) return false;
        return !_store.ToBytes().AsSpan().SequenceEqual(_deckBaselineBytes);
    }
    private OfficerBankInfo? SelectedBank() => BankCombo.SelectedItem as OfficerBankInfo;
    private void MoveOfficerUp_Click(object sender, RoutedEventArgs e)
    {
        var record = SelectedRecord;
        if (record is null) return;
        if (record.RecordIndex == 0)
        {
            SetStatus("The selected officer is already at ID 3001.");
            return;
        }

        MoveSelectedOfficer(record.RecordIndex - 1, swapOnly: false);
    }

    private void MoveOfficerDown_Click(object sender, RoutedEventArgs e)
    {
        var record = SelectedRecord;
        if (record is null) return;
        if (record.RecordIndex >= San14Constants.RecordCount - 1)
        {
            SetStatus("The selected officer is already at the final slot.");
            return;
        }

        MoveSelectedOfficer(record.RecordIndex + 1, swapOnly: false);
    }

    private void MoveOfficerToId_Click(object sender, RoutedEventArgs e)
    {
        try { MoveSelectedOfficer(ReadTargetOfficerIndex(), swapOnly: false); }
        catch (Exception ex) { ShowError(ex); }
    }

    private void SwapOfficerId_Click(object sender, RoutedEventArgs e)
    {
        try { MoveSelectedOfficer(ReadTargetOfficerIndex(), swapOnly: true); }
        catch (Exception ex) { ShowError(ex); }
    }
    private int ReadTargetOfficerIndex()
    {
        if (!int.TryParse(TargetOfficerIdBox.Text.Trim(), out var id) ||
            id < San14Constants.OfficerIdBase ||
            id >= San14Constants.OfficerIdBase + San14Constants.RecordCount)
        {
            throw new InvalidOperationException($"Target ID must be {San14Constants.OfficerIdBase} to {San14Constants.OfficerIdBase + San14Constants.RecordCount - 1}.");
        }

        return id - San14Constants.OfficerIdBase;
    }

    private void MoveSelectedOfficer(int targetIndex, bool swapOnly)
    {
        try
        {
            var record = SelectedRecord ?? throw new InvalidOperationException("Select an officer first.");
            var oldId = record.Id;
            var targetOldId = _store.Records[targetIndex].Id;
            var moved = swapOnly
                ? OfficerSlotService.Swap(_store.Records, record.RecordIndex, targetIndex)
                : OfficerSlotService.Move(_store.Records, record.RecordIndex, targetIndex);
            OfficerGrid.Items.Refresh();
            OfficerGrid.SelectedItem = moved;
            OfficerGrid.ScrollIntoView(moved);
            DetailPanel.DataContext = moved;
            TargetOfficerIdBox.Text = moved.Id.ToString();
            UpdateSelectedFace();
            var action = swapOnly ? "Swapped" : "Moved";
            var targetDescription = swapOnly && targetOldId != 0 ? $" (previous target ID {targetOldId})" : string.Empty;
            SetStatus($"{action} officer from ID {oldId} to ID {moved.Id}{targetDescription}. Relationship references followed each officer. Save Current Deck to keep the change.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }
    private void NormalizeYomi_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var repaired = NormalizeAllReadings();
            OfficerGrid.Items.Refresh();
            DetailPanel.DataContext = null;
            DetailPanel.DataContext = SelectedRecord;
            SetStatus(repaired == 0
                ? "All yomi fields are already normalized."
                : $"Normalized yomi fields for {repaired} officers. Save Current Deck to keep the repair.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private int NormalizeAllReadings()
    {
        var repaired = 0;
        foreach (var record in _store.Records.Where(x => x.IsUsed))
        {
            if (record.NormalizeReadingSegments()) repaired++;
        }

        return repaired;
    }
    private void CreateDeck_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var banks = _bankService.ListBanks();
            var nextNumber = 2;
            while (banks.Any(x =>
                       string.Equals(x.Name, $"Deck {nextNumber}", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(x.Name, $"繝・ャ繧ｭ{nextNumber}", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(x.Name, $"繝・ャ繧ｭ {nextNumber}", StringComparison.OrdinalIgnoreCase)))
            {
                nextNumber++;
            }
            var dialog = new NewDeckDialog($"Deck {nextNumber}") { Owner = this };
            if (dialog.ShowDialog() != true) return;
            var path = _bankService.GetBankPath(dialog.DeckName);
            if (File.Exists(path))
            {
                throw new InvalidOperationException($"Deck already exists: {dialog.DeckName}");
            }

            var bytes = FamilyPrototypeService.CreateBlankBank(_store.EmptyTemplate);
            path = _bankService.SaveBank(dialog.DeckName, bytes, overwrite: false);
            LoadDeckBytes(bytes);
            _currentBankPath = path;
            BankNameTextBox.Text = dialog.DeckName;
            RefreshBanks(path);
            RefreshRecordView($"Created empty deck {dialog.DeckName}.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void SaveCurrentDeck_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_store.Records.Count == 0)
            {
                SetStatus("No deck is loaded.");
                return;
            }

            if (string.IsNullOrWhiteSpace(_currentBankPath))
            {
                SaveBank_Click(sender, e);
                return;
            }

            var name = Path.GetFileNameWithoutExtension(_currentBankPath);
            if (string.Equals(name, BankService.OriginalDeckName, StringComparison.OrdinalIgnoreCase))
            {
                SetStatus("Deck 1 - Original is protected. Create Deck 2 (or later) for editing.");
                return;
            }

            if (!ValidateUniqueOfficerNames("save this deck")) return;
            if (!ConfirmDuplicateFaceIds("save this deck")) return;

            var normalizedYomi = NormalizeAllReadings();
            var savedBytes = _store.ToBytes();
            var path = _bankService.SaveBank(name, savedBytes);
            _deckBaselineBytes = savedBytes.ToArray();
            _currentBankPath = path;
            BankNameTextBox.Text = name;
            RefreshBanks(path);
            SetStatus($"Saved current deck {name}. Normalized yomi: {normalizedYomi}.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void ApplyCurrentDeckToGame_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_currentBankPath))
            {
                SetStatus("Select a saved deck before applying it to GAME DATA.");
                return;
            }

            if (string.IsNullOrWhiteSpace(_gameDataPath) || !File.Exists(_gameDataPath))
            {
                SetStatus("GAME DATA editdataex.s14 is not available.");
                return;
            }

            if (!ValidateUniqueOfficerNames("apply this deck to GAME DATA")) return;
            if (!ConfirmDuplicateFaceIds("apply this deck to GAME DATA")) return;

            var deckName = Path.GetFileNameWithoutExtension(_currentBankPath);
            var message = $@"Apply this deck to the live game data?

Deck: {deckName}
Target: {_gameDataPath}

The live files will be backed up first. The editor will remain on this deck.";
            var answer = WpfMessageBox.Show(
                this,
                message,
                "Apply deck to GAME DATA",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return;

            var normalizedYomi = 0;
            if (!string.Equals(deckName, BankService.OriginalDeckName, StringComparison.OrdinalIgnoreCase))
            {
                normalizedYomi = NormalizeAllReadings();
                var savedBytes = _store.ToBytes();
                _currentBankPath = _bankService.SaveBank(deckName, savedBytes);
                _deckBaselineBytes = savedBytes.ToArray();
            }

            var relatedHp = Path.Combine(Path.GetDirectoryName(_gameDataPath)!, "edithpdataex.s14");
            var backup = _backupService.CreateBackup(new[] { _gameDataPath, relatedHp }, "before_apply_deck");
            File.WriteAllBytes(_gameDataPath, _store.ToBytes());
            RefreshBackups();
            RefreshBanks(_currentBankPath);
            SetStatus($"Applied {deckName} to GAME DATA. Normalized yomi: {normalizedYomi}. Backup: {backup}");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }
    private void DeckTabList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_suppressDeckTabSelection || DeckTabList.SelectedItem is not OfficerBankInfo bank) return;
        if (string.Equals(bank.Path, _currentBankPath, StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            var currentDeckName = string.IsNullOrWhiteSpace(_currentBankPath)
                ? null
                : Path.GetFileNameWithoutExtension(_currentBankPath);
            var currentDeckCanBeEdited = !string.IsNullOrWhiteSpace(currentDeckName) &&
                !string.Equals(currentDeckName, BankService.OriginalDeckName, StringComparison.OrdinalIgnoreCase);
            if (_store.Records.Count > 0 && currentDeckCanBeEdited && HasUnsavedDeckChanges())
            {
                var answer = WpfMessageBox.Show(
                    this,
                    $"Switch to deck '{bank.Name}'?\n\nUnsaved changes in the current editor will be discarded.",
                    "Switch deck",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (answer != MessageBoxResult.Yes)
                {
                    RefreshBanks(_currentBankPath);
                    return;
                }
            }

            var bytes = _bankService.LoadBank(bank);
            LoadDeckBytes(bytes);
            _currentBankPath = bank.Path;
            BankNameTextBox.Text = bank.Name;
            RefreshBanks(bank.Path);
            RefreshRecordView($"Switched to deck {bank.Name}.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
            RefreshBanks(_currentBankPath);
        }
    }

    private void ImportOfficerFromDeck_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_store.Records.Count == 0)
            {
                SetStatus("Load or create a deck first.");
                return;
            }

            var dialog = new ImportOfficerDialog(_bankService, _bankService.ListBanks(), _currentBankPath) { Owner = this };
            if (dialog.ShowDialog() != true || dialog.SelectedOfficer is null) return;

            var imported = _store.AddFromTemplate(dialog.SelectedOfficer);
            imported.FatherId = 0;
            imported.MotherId = 0;
            imported.SpouseId = 0;
            imported.SwornSiblingId = 0;
            imported.RelationId1 = 0;
            OfficerGrid.Items.Refresh();
            OfficerGrid.SelectedItem = imported;
            OfficerGrid.ScrollIntoView(imported);
            UpdateSelectedFace();
            SetStatus($"Imported {imported.DisplayName} from {dialog.SelectedDeck?.Name}. Assigned new ID {imported.Id}; relationships were cleared.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }
    private void OpenFamilyWorkshop_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_store.Records.Count == 0)
            {
                SetStatus("Load editdataex.s14 or a bank before opening Family / Deck Lab.");
                return;
            }

            var dialog = new FamilyWorkshopDialog(
                _store,
                _bankService,
                _faceStore,
                _aiNameService,
                _aiBiographyService,
                _aiSettings,
                SelectedRecord)
            {
                Owner = this
            };
            dialog.ShowDialog();
            SetupOfficerView();
            OfficerGrid.Items.Refresh();
            RefreshBanks();
            UpdateSelectedFace();
            SetStatus(dialog.ChangeSummary);
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }
    private void NewOfficer_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new NewOfficerDialog(_store.Records, SelectedRecord)
            {
                Owner = this
            };
            if (dialog.ShowDialog() != true || dialog.SelectedTemplate is null)
            {
                return;
            }

            var added = _store.AddFromTemplate(dialog.SelectedTemplate);
            if (!string.IsNullOrWhiteSpace(dialog.EnteredFamilyName))
            {
                added.FamilyName = dialog.EnteredFamilyName;
            }

            if (!string.IsNullOrWhiteSpace(dialog.EnteredGivenName))
            {
                added.GivenName = dialog.EnteredGivenName;
            }

            if (!string.IsNullOrWhiteSpace(dialog.EnteredExtraName))
            {
                added.ExtraName = dialog.EnteredExtraName;
            }

            if (!string.IsNullOrWhiteSpace(dialog.EnteredReading))
            {
                ApplyReading(added, dialog.EnteredReading);
            }

            OfficerGrid.Items.Refresh();
            OfficerGrid.SelectedItem = added;
            OfficerGrid.ScrollIntoView(added);
            SetStatus($"Created record {added.RecordIndex} as ID {added.Id} from {dialog.SelectedTemplate.DisplayName}. Save to write it to disk.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }
    private void AddClone_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var template = SelectedRecord ?? _store.Records.LastOrDefault(x => x.IsUsed);
            if (template is null)
            {
                SetStatus("No template record is available.");
                return;
            }

            var added = _store.AddFromTemplate(template);
            OfficerGrid.SelectedItem = added;
            OfficerGrid.ScrollIntoView(added);
            SetStatus($"Added record {added.RecordIndex} as ID {added.Id}. Save to write it to disk.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var record = SelectedRecord;
            if (record is null)
            {
                return;
            }

            var result = WpfMessageBox.Show(
                this,
                $"Delete record {record.RecordIndex}: {record.DisplayName}?",
                "Delete custom officer",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            _store.Delete(record);
            OfficerGrid.SelectedIndex = record.RecordIndex;
            SetStatus($"Deleted record {record.RecordIndex}. Save to write it to disk.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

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
    private void RandomBonds_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var record = SelectedRecord;
            if (record is null)
            {
                return;
            }

            var candidates = _store.Records
                .Where(x => x.IsUsed && x.Id != record.Id)
                .Where(x => x.Id != record.FatherId && x.Id != record.MotherId && x.Id != record.SpouseId)
                .Select(x => new
                {
                    Record = x,
                    Score = Random.Shared.Next(100)
                        + (x.FamilyName == record.FamilyName && !string.IsNullOrWhiteSpace(record.FamilyName) ? 40 : 0)
                        + (Math.Abs(x.BirthYear - record.BirthYear) <= 5 ? 20 : 0)
                        + (x.Charm >= 90 ? 15 : 0)
                })
                .OrderByDescending(x => x.Score)
                .Select(x => x.Record)
                .Take(8)
                .OrderBy(_ => Random.Shared.Next())
                .ToList();

            if (candidates.Count == 0)
            {
                SetStatus("No relationship candidates are available.");
                return;
            }

            var affinityCandidates = candidates
                .Take(Math.Min(3, candidates.Count))
                .ToList();

            record.RelationId1 = affinityCandidates[0].Id;

            OfficerRecord? swornSibling = null;
            if (affinityCandidates.Count > 1 && Random.Shared.NextDouble() < 0.18)
            {
                swornSibling = affinityCandidates.FirstOrDefault(x => x.Id != record.RelationId1);
                if (swornSibling is not null)
                {
                    record.SwornSiblingId = swornSibling.Id;
                }
            }

            OfficerGrid.Items.Refresh();
            var affinityText = string.Join(", ", affinityCandidates.Select(x => x.DisplayName));
            var swornText = swornSibling is null ? "" : $", sworn sibling={swornSibling.DisplayName}";
            SetStatus($"Randomized bond candidates for {record.DisplayName}: relation1={affinityCandidates[0].DisplayName}{swornText}; affinity pool={affinityText}. Father, mother, spouse, and hate slots were not touched.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }
    private void CreateCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new SaveFileDialog
            {
                Title = "Create batch CSV template",
                Filter = "CSV files|*.csv|All files|*.*",
                FileName = "san14_batch_template.csv"
            };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            var template = SelectedRecord ?? _store.Records.FirstOrDefault(x => x.IsUsed);
            File.WriteAllText(dialog.FileName, CsvImporter.CreateTemplateCsv(template, _store.Records), CsvEncoding);
            SetStatus($"Created CSV template: {dialog.FileName}");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }
    private void ImportCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new OpenFileDialog
            {
                Title = "Import batch CSV",
                Filter = "CSV files|*.csv|All files|*.*"
            };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            var rows = CsvImporter.ReadRows(dialog.FileName);
            var importedRows = new List<(OfficerRecord Record, Dictionary<string, string> Row)>();
            foreach (var row in rows)
            {
                var templateIndex = CsvImporter.GetTemplateIndex(row);
                var template = templateIndex.HasValue && templateIndex.Value >= 0 && templateIndex.Value < _store.Records.Count
                    ? _store.Records[templateIndex.Value]
                    : SelectedRecord ?? _store.Records.LastOrDefault(x => x.IsUsed);

                if (template is null)
                {
                    throw new InvalidOperationException("No template record is available for CSV import.");
                }

                var record = _store.AddFromTemplate(template);
                CsvImporter.ApplyRow(record, row);
                importedRows.Add((record, row));
            }

            CsvImporter.ResolveRelationNames(_store.Records, importedRows);
            SetStatus($"Imported {importedRows.Count} records from CSV. Relation names were resolved to officer IDs where possible. Save to write them to disk.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void PatchCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new OpenFileDialog
            {
                Title = "Patch existing records from CSV",
                Filter = "CSV files|*.csv|All files|*.*"
            };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            var rows = CsvImporter.ReadRows(dialog.FileName);
            var patchedRows = new List<(OfficerRecord Record, Dictionary<string, string> Row)>();
            foreach (var row in rows)
            {
                var record = FindPatchTarget(row);
                if (record is null)
                {
                    throw new InvalidOperationException("CSV patch rows need RecordIndex or Id matching an existing officer.");
                }

                CsvImporter.ApplyRow(record, row);
                patchedRows.Add((record, row));
            }

            CsvImporter.ResolveRelationNames(_store.Records, patchedRows);
            OfficerGrid.Items.Refresh();
            UpdateSelectedFace();
            SetStatus($"Patched {patchedRows.Count} existing records from CSV. Save to write them to disk.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }
    private void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new SaveFileDialog
            {
                Title = "Export current records",
                Filter = "CSV files|*.csv|All files|*.*",
                FileName = "san14_custom_officers.csv"
            };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            File.WriteAllText(dialog.FileName, CsvImporter.ToCsv(_store.Records), CsvEncoding);
            SetStatus($"Exported CSV: {dialog.FileName}");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private OfficerRecord? FindPatchTarget(Dictionary<string, string> row)
    {
        var recordIndex = CsvImporter.GetRecordIndex(row);
        if (recordIndex is >= 0 && recordIndex.Value < _store.Records.Count)
        {
            var byIndex = _store.Records[recordIndex.Value];
            if (byIndex.IsUsed)
            {
                return byIndex;
            }
        }

        var id = CsvImporter.GetOfficerId(row);
        if (id is null)
        {
            return null;
        }

        var matches = _store.Records.Where(x => x.IsUsed && x.Id == id.Value).ToList();
        return matches.Count switch
        {
            0 => null,
            1 => matches[0],
            _ => throw new InvalidOperationException($"CSV Id {id.Value} matched multiple records. Use RecordIndex instead.")
        };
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

    private string? ExportFacePreviewPng(OfficerRecord record)
    {
        try
        {
            var image = _faceStore.LoadPreview(record.AddFaceSlot);
            if (image is null)
            {
                return null;
            }

            var tempDir = Path.Combine(Path.GetTempPath(), "San14OfficerTool", "face_previews");
            Directory.CreateDirectory(tempDir);
            var safeName = string.Join("_", record.DisplayName.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
            if (string.IsNullOrWhiteSpace(safeName))
            {
                safeName = $"record_{record.RecordIndex}";
            }

            var path = Path.Combine(tempDir, $"{record.RecordIndex:D3}_{safeName}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using var stream = File.Create(path);
            encoder.Save(stream);
            return path;
        }
        catch
        {
            return null;
        }
    }


    private void ApplyRawHex_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var record = SelectedRecord;
            if (record is null)
            {
                return;
            }

            record.RawHex = RawHexBox.Text;
            UpdateSelectedFace();
            SetStatus($"Applied raw hex to record {record.RecordIndex}.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }
    private void FaceSelect_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var record = SelectedRecord;
            if (record is null)
            {
                return;
            }

            if (_faceStore.FaceRoot is null)
            {
                SetStatus("Load ADD_FACE first.");
                return;
            }

            var dialog = new FaceSelectDialog(_faceStore, record.AddFaceSlot)
            {
                Owner = this
            };
            if (dialog.ShowDialog() != true || dialog.SelectedSlot is null)
            {
                return;
            }

            record.AddFaceSlot = dialog.SelectedSlot.Value;
            UpdateSelectedFace();
            OfficerGrid.Items.Refresh();
            SetStatus($"Changed {record.DisplayName} face slot to {dialog.SelectedSlot.Value} (CG tool no {dialog.SelectedSlot.Value + 1:D4}). Save to write it to disk.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }
    private void FormationSelect_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var record = SelectedRecord;
            if (record is null)
            {
                return;
            }

            var dialog = new FormationSelectDialog(FormationOptions, record.FormationMask)
            {
                Owner = this
            };
            if (dialog.ShowDialog() != true)
            {
                return;
            }

            record.FormationMask = dialog.SelectedMask;
            OfficerGrid.Items.Refresh();
            SetStatus($"Changed {record.DisplayName} formations to {record.FormationText}. Save to write it to disk.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }
    private void FacePrev_Click(object sender, RoutedEventArgs e) => AdjustSelectedFaceSlot(-1);

    private void FaceNext_Click(object sender, RoutedEventArgs e) => AdjustSelectedFaceSlot(1);

    private void AdjustSelectedFaceSlot(int delta)
    {
        var record = SelectedRecord;
        if (record is null)
        {
            return;
        }

        var current = record.AddFaceSlot ?? Math.Max(0, record.FaceId - San14Constants.CustomFaceBase);
        var next = Math.Max(0, current + delta);
        record.AddFaceSlot = next;
        UpdateSelectedFace();
        OfficerGrid.Items.Refresh();
        SetStatus($"Changed {record.DisplayName} face slot to {next} (CG tool no {next + 1:D4}). Save to write it to disk.");
    }

    private void OfficerRow_ToolTipOpening(object sender, System.Windows.Controls.ToolTipEventArgs e)
    {
        if (sender is not System.Windows.Controls.DataGridRow row
            || row.Item is not OfficerRecord record
            || !record.IsUsed)
        {
            e.Handled = true;
            return;
        }

        var slot = record.AddFaceSlot;
        BitmapSource? preview = null;
        if (slot is not null)
        {
            if (!_officerRowFaceCache.TryGetValue(slot.Value, out preview))
            {
                try
                {
                    // The official face tool calls EDIT_KAO_S "size small"; use it for list-row portraits.
                    preview = _faceStore.LoadListPreview(slot);
                }
                catch
                {
                    preview = null;
                }
                _officerRowFaceCache[slot.Value] = preview;
            }
        }

        if (preview is null)
        {
            e.Handled = true;
            return;
        }

        row.ToolTip = new System.Windows.Controls.Image
        {
            Source = preview,
            Width = 144,
            Height = 144,
            Stretch = System.Windows.Media.Stretch.UniformToFill,
            Margin = new Thickness(3)
        };
    }

    private void OfficerGrid_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        DetailPanel.DataContext = SelectedRecord;
        if (SelectedRecord is not null) TargetOfficerIdBox.Text = SelectedRecord.Id.ToString();
        UpdateSelectedFace();
    }

    private void OfficerGrid_CellEditEnding(object sender, System.Windows.Controls.DataGridCellEditEndingEventArgs e)
    {
        Dispatcher.BeginInvoke(UpdateSelectedFace);
    }

    private void LoadDefault(bool openOriginalDeck)
    {
        try
        {
            var faceRoot = FaceStore.FindDefaultFaceRoot();
            if (faceRoot is not null)
            {
                LoadFaces(faceRoot);
            }

            var editData = San14DataStore.FindDefaultEditDataPath();
            if (editData is null)
            {
                SetStatus("Default editdataex.s14 was not found.");
                return;
            }

            LoadData(editData);
            if (!openOriginalDeck) return;

            var original = EnsureOriginalDeckSnapshot();
            var bytes = _bankService.LoadBank(original);
            LoadDeckBytes(bytes);
            _currentBankPath = original.Path;
            BankNameTextBox.Text = original.Name;
            RefreshBanks(original.Path);
            RefreshRecordView($"Opened protected baseline {original.Name}. Create Deck 2 (or later) to edit.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private OfficerBankInfo EnsureOriginalDeckSnapshot()
    {
        var path = _bankService.GetBankPath(BankService.OriginalDeckName);
        if (!File.Exists(path))
        {
            _bankService.SaveBank(BankService.OriginalDeckName, _store.ToBytes(), overwrite: false);
        }

        return _bankService.ListBanks().First(x =>
            string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase));
    }

    private void LoadData(string path)
    {
        _store.Load(path);
        _gameDataPath = path;
        _currentBankPath = null;
        RefreshBanks();
        SetupOfficerView();
        EditPathText.Text = $"GAME DATA: {path}";
        var firstUsed = _store.Records.FirstOrDefault(x => x.IsUsed);
        if (firstUsed is not null)
        {
            OfficerGrid.SelectedItem = firstUsed;
        }

        var used = _store.Records.Count(x => x.IsUsed);
        SetStatus($"Viewing GAME DATA (read only): {used}/{San14Constants.RecordCount} records.");
    }

    private void LoadFaces(string path)
    {
        _faceStore.Load(path);
        _officerRowFaceCache.Clear();
        FacePathText.Text = $"Faces: {path}";
        UpdateSelectedFace();
        SetStatus($"Loaded ADD_FACE metadata. Occupied slots: {_faceStore.OccupiedSlots.Count}.");
    }

    private void UpdateSelectedFace()
    {
        var record = SelectedRecord;
        if (record is null)
        {
            FaceImage.Source = null;
            FaceNameText.Text = string.Empty;
            return;
        }

        var slot = record.AddFaceSlot;
        if (slot is null)
        {
            FaceImage.Source = null;
            FaceNameText.Text = $"FaceId {record.FaceId} is not an ADD_FACE slot.";
            return;
        }

        var faceName = _faceStore.GetName(slot);
        var previousName = slot.Value > 0 ? _faceStore.GetName(slot.Value - 1) : string.Empty;
        var nextName = _faceStore.GetName(slot.Value + 1);
        var previewPath = _faceStore.GetPreviewPath(slot);
        var exists = _faceStore.HasPreview(slot) ? "exists" : "missing";
        var officialNo = slot.Value + 1;
        var previousLabel = slot.Value > 0
            ? $"Prev slot {slot.Value - 1} / no {slot.Value:D4}: {previousName}"
            : "Prev: none";
        var nextLabel = $"Next slot {slot.Value + 1} / no {slot.Value + 2:D4}: {nextName}";
        FaceNameText.Text =
            $"ADD_FACE file slot {slot.Value} / CG tool no {officialNo:D4}: {faceName} ({exists})\n" +
            $"{previousLabel} / {nextLabel}\n" +
            $"File: {previewPath}";

        try
        {
            FaceImage.Source = _faceStore.LoadListPreview(slot);
        }
        catch (Exception ex)
        {
            FaceImage.Source = null;
            FaceNameText.Text += $"\nPreview failed: {ex.Message}";
        }
    }

    private static void ApplyReading(OfficerRecord record, string reading)
    {
        record.Reading1 = TakeText(reading, 0, San14Constants.ReadingTextChars);
        record.Reading2 = TakeText(reading, San14Constants.ReadingTextChars, San14Constants.ReadingTextChars);
    }

    private static string TakeText(string value, int start, int count)
    {
        if (start >= value.Length)
        {
            return string.Empty;
        }

        return value.Substring(start, Math.Min(count, value.Length - start));
    }
    private void RefreshBackups()
    {
        BackupCombo.ItemsSource = _backupService.ListBackups();
        if (BackupCombo.Items.Count > 0)
        {
            BackupCombo.SelectedIndex = 0;
        }
    }

    private void RefreshBanks(string? selectedPath = null)
    {
        var banks = _bankService.ListBanks();
        var activePath = selectedPath ?? _currentBankPath;
        OfficerBankInfo? selected;
        _suppressDeckTabSelection = true;
        try
        {
            BankCombo.ItemsSource = banks;
            DeckTabList.ItemsSource = banks;
            selected = string.IsNullOrWhiteSpace(activePath)
                ? null
                : banks.FirstOrDefault(x => string.Equals(x.Path, activePath, StringComparison.OrdinalIgnoreCase));
            BankCombo.SelectedItem = selected ?? banks.FirstOrDefault();
            DeckTabList.SelectedItem = selected;
        }
        finally
        {
            _suppressDeckTabSelection = false;
        }

        UpdateDeckEditingState(selected);
        if (string.IsNullOrWhiteSpace(BankNameTextBox.Text))
        {
            var used = _store.Records.Count(x => x.IsUsed);
            BankNameTextBox.Text = BankService.DefaultBankName(used);
        }
    }

    private void UpdateDeckEditingState(OfficerBankInfo? selected)
    {
        var hasDeck = selected is not null;
        var isOriginal = hasDeck && string.Equals(
            selected!.Name,
            BankService.OriginalDeckName,
            StringComparison.OrdinalIgnoreCase);
        var canEdit = hasDeck && !isOriginal;

        OfficerGrid.IsReadOnly = !canEdit;
        DetailPanel.IsEnabled = canEdit;
        DeckEditActionsPanel.IsEnabled = canEdit;
        TopAddCloneButton.IsEnabled = canEdit;
        TopDeleteButton.IsEnabled = canEdit;
        TopImportCsvButton.IsEnabled = canEdit;
        TopPatchCsvButton.IsEnabled = canEdit;
        ApplyToGameButton.IsEnabled = hasDeck;
        GameDataButton.IsEnabled = hasDeck;

        CurrentDeckText.Text = selected is null
            ? "LIVE / READ ONLY"
            : isOriginal
                ? "ORIGINAL / READ ONLY"
                : $"{selected.Name} / EDITING";
    }

    private void RefreshRecordView(string status)
    {
        SetupOfficerView();
        OfficerGrid.Items.Refresh();
        var firstUsed = _store.Records.FirstOrDefault(x => x.IsUsed);
        if (firstUsed is not null)
        {
            OfficerGrid.SelectedItem = firstUsed;
            OfficerGrid.ScrollIntoView(firstUsed);
        }
        else
        {
            OfficerGrid.SelectedIndex = _store.Records.Count > 0 ? 0 : -1;
        }

        var used = _store.Records.Count(x => x.IsUsed);
        UpdateSelectedFace();
        SetStatus($"{status} Loaded {used}/{San14Constants.RecordCount} records.");
    }

    private void SetStatus(string message)
    {
        StatusText.Text = message;
    }

    private void SetBusy(bool isBusy, string? message = null)
    {
        BusyProgress.Visibility = isBusy ? Visibility.Visible : Visibility.Collapsed;
        if (!string.IsNullOrWhiteSpace(message))
        {
            SetStatus(message);
        }
    }

    private void SetupOfficerView()
    {
        _officerView = CollectionViewSource.GetDefaultView(_store.Records);
        _officerView.Filter = item => item is OfficerRecord record && MatchesAllFilters(record);
        OfficerGrid.ItemsSource = _officerView;
        _officerView.Refresh();
        UpdateVisibleCount();
    }

    private bool MatchesAllFilters(OfficerRecord record) => ActiveFilters.All(filter =>
        MatchesFilter(GetFilterValue(record, filter.Column), filter.Query));

    private static object GetFilterValue(OfficerRecord r, string column) => column switch
    {
        "Record #" => r.RecordIndex, "SET" => r.IsBatchSelected ? "true" : "false", "Used" => r.IsUsed ? "true" : "false",
        "ID" => r.Id, "Name" => r.DisplayName, "Family" => r.FamilyName, "Given" => r.GivenName,
        "Yomi" => r.Reading, "FaceId" => r.FaceId, "FaceSlot" => r.AddFaceSlot ?? -1, "FaceNo" => r.OfficialFaceNo ?? -1,
        "Sex" => r.GenderText, "Birth" => (int)r.BirthYear, "Death" => r.DeathYear,
        "Lead" => (int)r.Leadership, "War" => (int)r.War, "Int" => (int)r.Intelligence,
        "Pol" => (int)r.Politics, "Cha" => (int)r.Charm, "Traits" => r.TraitsText,
        "Tactics" => r.TacticsText, "Formation" => r.FormationText, "Doctrine" => r.DoctrineText,
        "Policy" => r.PolicyText, "Policy Lv" => (int)r.PolicyLevel, "Voice" => r.VoiceToneText,
        "Relations" => r.RelationsText, "Bio" => r.Biography, _ => string.Empty
    };

    private static bool MatchesFilter(object value, string query)
    {
        query = query.Trim();
        if (value is int number)
        {
            if (query.StartsWith(">=") && int.TryParse(query[2..], out var min)) return number >= min;
            if (query.StartsWith("<=") && int.TryParse(query[2..], out var max)) return number <= max;
            if (query.StartsWith(">") && int.TryParse(query[1..], out min)) return number > min;
            if (query.StartsWith("<") && int.TryParse(query[1..], out max)) return number < max;
            var rangeParts = query.Split('-', 2, StringSplitOptions.TrimEntries);
            if (rangeParts.Length == 2 && int.TryParse(rangeParts[0], out min) && int.TryParse(rangeParts[1], out max))
                return number >= Math.Min(min, max) && number <= Math.Max(min, max);
            if (int.TryParse(query, out var exact)) return number == exact;
        }
        return Convert.ToString(value)?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;
    }

    private void AddFilter_Click(object sender, RoutedEventArgs e)
    {
        var column = FilterColumnCombo.SelectedItem as string;
        var query = FilterValueBox.Text.Trim();
        if (string.Equals(column, "Birth", StringComparison.Ordinal))
        {
            var to = FilterValueToBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(query) && string.IsNullOrWhiteSpace(to)) return;
            if (!string.IsNullOrWhiteSpace(query) && !int.TryParse(query, out _))
            {
                SetStatus("Birth From must be a number.");
                FilterValueBox.Focus();
                return;
            }
            if (!string.IsNullOrWhiteSpace(to) && !int.TryParse(to, out _))
            {
                SetStatus("Birth To must be a number.");
                FilterValueToBox.Focus();
                return;
            }

            query = !string.IsNullOrWhiteSpace(query) && !string.IsNullOrWhiteSpace(to)
                ? $"{query}-{to}"
                : !string.IsNullOrWhiteSpace(query) ? $">={query}" : $"<={to}";
        }
        if (string.IsNullOrWhiteSpace(column) || string.IsNullOrWhiteSpace(query)) return;
        ActiveFilters.Add(new OfficerFilter(column, query));
        FilterValueBox.Clear();
        FilterValueToBox.Clear();
        RefreshOfficerFilter();
    }

    private void FilterColumnCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (FilterValueBox is null || FilterValueToBox is null || FilterFromLabel is null || FilterToLabel is null) return;
        var isBirthRange = string.Equals(FilterColumnCombo.SelectedItem as string, "Birth", StringComparison.Ordinal);
        var rangeVisibility = isBirthRange ? Visibility.Visible : Visibility.Collapsed;
        FilterFromLabel.Visibility = rangeVisibility;
        FilterToLabel.Visibility = rangeVisibility;
        FilterValueToBox.Visibility = rangeVisibility;
        FilterValueBox.Width = isBirthRange ? 85 : 170;
        FilterValueBox.ToolTip = isBirthRange
            ? "Earliest birth year; leave blank for no lower bound"
            : "Text: partial match. Numbers: 90, >=90, 3001-3050";
        if (!isBirthRange) FilterValueToBox.Clear();
    }

    private void FilterValueBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Enter) return;
        AddFilter_Click(sender, e);
        e.Handled = true;
    }

    private void ClearFilters_Click(object sender, RoutedEventArgs e)
    {
        ActiveFilters.Clear();
        RefreshOfficerFilter();
    }

    private void RefreshOfficerFilter()
    {
        _officerView?.Refresh();
        UpdateVisibleCount();
    }

    private void UpdateVisibleCount()
    {
        if (VisibleCountText is null || _officerView is null) return;
        var visible = _officerView.Cast<OfficerRecord>().Count(x => x.IsUsed);
        VisibleCountText.Text = $"Visible: {visible}";
    }

    private IEnumerable<OfficerRecord> VisibleUsedRecords() => (_officerView ?? CollectionViewSource.GetDefaultView(_store.Records))
        .Cast<OfficerRecord>().Where(x => x.IsUsed);

    private void SyncGameDataToDeck_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_currentBankPath))
                throw new InvalidOperationException("Open an editable deck first.");
            if (string.IsNullOrWhiteSpace(_gameDataPath) || !File.Exists(_gameDataPath))
                throw new InvalidOperationException("GAME DATA editdataex.s14 was not found.");

            var gameStore = new San14DataStore();
            gameStore.Load(_gameDataPath);
            var currentById = _store.Records.Where(x => x.IsUsed).GroupBy(x => x.Id).ToDictionary(x => x.Key, x => x.First());
            var reservedIndexes = new HashSet<int>();
            var plans = new List<GameDataSyncPlan>();

            foreach (var game in gameStore.Records.Where(x => x.IsUsed))
            {
                if (currentById.TryGetValue(game.Id, out var current))
                {
                    if (current.RawBytes.AsSpan().SequenceEqual(game.RawBytes)) continue;
                    plans.Add(new GameDataSyncPlan(current, game, new GameDataSyncChange("Update", game.Id, game.DisplayName, DescribeOfficerDifference(current, game))));
                    reservedIndexes.Add(current.RecordIndex);
                    continue;
                }

                var target = _store.Records.FirstOrDefault(x => !x.IsUsed && !reservedIndexes.Contains(x.RecordIndex))
                    ?? throw new InvalidOperationException("GAME DATA additions cannot be merged because the current deck has no empty officer slots.");
                reservedIndexes.Add(target.RecordIndex);
                plans.Add(new GameDataSyncPlan(target, game, new GameDataSyncChange("Add", game.Id, game.DisplayName, $"New officer → row {target.RecordIndex}")));
            }

            if (plans.Count == 0)
            {
                WpfMessageBox.Show(this, "No differences were found between GAME DATA and the current deck.", "GAME DATA sync", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new GameDataSyncDialog(plans.Select(x => x.Change).ToList()) { Owner = this };
            if (dialog.ShowDialog() != true) return;
            foreach (var plan in plans) plan.Target.ReplaceBytes(plan.Source.RawBytes.ToArray());
            OfficerGrid.Items.Refresh();
            RefreshOfficerFilter();
            UpdateSelectedFace();
            SetStatus($"Merged {plans.Count} GAME DATA changes into the current deck. Review them, then Save Current Deck.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private static string DescribeOfficerDifference(OfficerRecord oldValue, OfficerRecord newValue)
    {
        var changes = new List<string>();
        Add("Name", oldValue.DisplayName, newValue.DisplayName);
        Add("Yomi", oldValue.Reading, newValue.Reading);
        Add("FaceId", oldValue.FaceId, newValue.FaceId);
        Add("Sex", oldValue.GenderText, newValue.GenderText);
        Add("Birth", oldValue.BirthYear, newValue.BirthYear);
        Add("Death", oldValue.DeathYear, newValue.DeathYear);
        Add("Stats", $"{oldValue.Leadership}/{oldValue.War}/{oldValue.Intelligence}/{oldValue.Politics}/{oldValue.Charm}", $"{newValue.Leadership}/{newValue.War}/{newValue.Intelligence}/{newValue.Politics}/{newValue.Charm}");
        Add("Traits", oldValue.TraitsText, newValue.TraitsText);
        Add("Tactics", oldValue.TacticsText, newValue.TacticsText);
        Add("Formation", oldValue.FormationText, newValue.FormationText);
        Add("Doctrine", oldValue.DoctrineText, newValue.DoctrineText);
        Add("Policy", $"{oldValue.PolicyText} Lv{oldValue.PolicyLevel}", $"{newValue.PolicyText} Lv{newValue.PolicyLevel}");
        Add("Relations", oldValue.RelationsText, newValue.RelationsText);
        Add("Bio", oldValue.Biography, newValue.Biography);
        return changes.Count == 0 ? "Other binary fields changed" : string.Join("; ", changes);

        void Add(string label, object? before, object? after)
        {
            var a = Convert.ToString(before) ?? string.Empty;
            var b = Convert.ToString(after) ?? string.Empty;
            if (!string.Equals(a, b, StringComparison.Ordinal)) changes.Add($"{label}: {Shorten(a)} → {Shorten(b)}");
        }
        static string Shorten(string value) => value.Length <= 32 ? value : value[..29] + "...";
    }
    private void SelectAllBatch_Click(object sender, RoutedEventArgs e)
    {
        var visible = VisibleUsedRecords().ToList();
        foreach (var record in visible) record.SetBatchSelected(true, notify: false);
        OfficerGrid.Items.Refresh();
        SetStatus($"SET checked {visible.Count} currently visible officers.");
    }

    private void ClearBatchSelection_Click(object sender, RoutedEventArgs e)
    {
        var visible = VisibleUsedRecords().ToList();
        foreach (var record in visible) record.SetBatchSelected(false, notify: false);
        OfficerGrid.Items.Refresh();
        SetStatus($"Cleared SET for {visible.Count} currently visible officers.");
    }

    private void BatchEdit_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            OfficerGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Cell, true);
            OfficerGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true);
            var targets = _store.Records.Where(x => x.IsUsed && x.IsBatchSelected).ToList();
            if (targets.Count == 0)
            {
                SetStatus("Check one or more officers in the Set column first.");
                return;
            }

            var source = SelectedRecord is { IsUsed: true } selected ? selected : targets[0];
            var dialog = new BatchEditDialog(targets, _store.Records.ToList(), source) { Owner = this };
            if (dialog.ShowDialog() != true) return;
            OfficerGrid.Items.Refresh();
            UpdateSelectedFace();
            SetStatus($"Batch-edited {dialog.ChangedCount} officers. Save Current Deck to keep the changes.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void CheckDuplicateFaceIds_Click(object sender, RoutedEventArgs e)
    {
        var duplicates = FindDuplicateFaceIds();
        if (duplicates.Count == 0)
        {
            WpfMessageBox.Show(this, "No duplicate FaceIds were found among used officers.", "FaceId duplicate check", MessageBoxButton.OK, MessageBoxImage.Information);
            SetStatus("FaceId duplicate check: no duplicates.");
            return;
        }

        var details = FormatDuplicateFaceIds(duplicates);
        WpfMessageBox.Show(this, $"Duplicate FaceIds were found:\n\n{details}", "FaceId duplicate check", MessageBoxButton.OK, MessageBoxImage.Warning);
        var first = duplicates[0].ToList()[0];
        OfficerGrid.SelectedItem = first;
        OfficerGrid.ScrollIntoView(first);
        SetStatus($"Found {duplicates.Count} duplicate FaceId groups. Moved to the first matching officer.");
    }

    private List<IGrouping<int, OfficerRecord>> FindDuplicateFaceIds() => _store.Records
        .Where(x => x.IsUsed && x.FaceId > 0)
        .GroupBy(x => x.FaceId)
        .Where(x => x.Count() > 1)
        .OrderBy(x => x.Key)
        .ToList();

    private static string FormatDuplicateFaceIds(IEnumerable<IGrouping<int, OfficerRecord>> groups)
    {
        const int maxGroups = 20;
        var list = groups.ToList();
        var lines = list.Take(maxGroups).Select(group =>
            $"FaceId {group.Key}: " + string.Join(", ", group.Select(x => $"{x.DisplayName} (ID {x.Id})")));
        var text = string.Join(Environment.NewLine, lines);
        return list.Count > maxGroups ? text + $"\n... and {list.Count - maxGroups} more groups" : text;
    }

    private bool ConfirmDuplicateFaceIds(string action)
    {
        var duplicates = FindDuplicateFaceIds();
        if (duplicates.Count == 0) return true;
        var details = FormatDuplicateFaceIds(duplicates);
        return WpfMessageBox.Show(this,
            $"Duplicate FaceIds exist:\n\n{details}\n\nContinue to {action}?",
            "Duplicate FaceId warning", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
    }
    private List<IGrouping<(string FamilyName, string GivenName), OfficerRecord>> FindDuplicateOfficerNames() => _store.Records
        .Where(x => x.IsUsed &&
                    (!string.IsNullOrWhiteSpace(x.FamilyName) || !string.IsNullOrWhiteSpace(x.GivenName)))
        .GroupBy(x => (FamilyName: x.FamilyName.Trim(), GivenName: x.GivenName.Trim()))
        .Where(x => x.Count() > 1)
        .OrderBy(x => x.Key.FamilyName, StringComparer.Ordinal)
        .ThenBy(x => x.Key.GivenName, StringComparer.Ordinal)
        .ToList();

    private static string FormatDuplicateOfficerNames(
        IEnumerable<IGrouping<(string FamilyName, string GivenName), OfficerRecord>> groups)
    {
        const int maxGroups = 20;
        var list = groups.ToList();
        var lines = list.Take(maxGroups).Select(group =>
            $"{group.Key.FamilyName}{group.Key.GivenName}: " +
            string.Join(", ", group.OrderBy(x => x.Id).Select(x => $"ID {x.Id}")));
        var text = string.Join(Environment.NewLine, lines);
        return list.Count > maxGroups ? text + $"\n... and {list.Count - maxGroups} more groups" : text;
    }

    private bool ValidateUniqueOfficerNames(string action)
    {
        var duplicates = FindDuplicateOfficerNames();
        if (duplicates.Count == 0) return true;

        var first = duplicates[0].OrderBy(x => x.Id).First();
        OfficerGrid.SelectedItem = first;
        OfficerGrid.ScrollIntoView(first);

        var details = FormatDuplicateOfficerNames(duplicates);
        SetStatus($"Cannot {action}: found {duplicates.Count} duplicate officer-name groups.");
        WpfMessageBox.Show(this,
            $"Duplicate officer names are not allowed in a deck:\n\n{details}\n\n" +
            "A family name or given name may be reused separately, but the same family-name + given-name combination must be unique.",
            "Duplicate officer names", MessageBoxButton.OK, MessageBoxImage.Warning);
        return false;
    }

    private void ShowError(Exception ex)
    {
        SetStatus(ex.Message);
        WpfMessageBox.Show(this, ex.Message, "San14 Officer Tool", MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
public sealed record OfficerFilter(string Column, string Query)
{
    public string Display => $"{Column}: {Query}";
}

internal sealed record GameDataSyncPlan(OfficerRecord Target, OfficerRecord Source, GameDataSyncChange Change);





