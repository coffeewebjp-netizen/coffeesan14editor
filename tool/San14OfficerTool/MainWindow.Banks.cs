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

    private OfficerBankInfo? SelectedBank() => BankCombo.SelectedItem as OfficerBankInfo;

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

}

internal sealed record GameDataSyncPlan(OfficerRecord Target, OfficerRecord Source, GameDataSyncChange Change);
