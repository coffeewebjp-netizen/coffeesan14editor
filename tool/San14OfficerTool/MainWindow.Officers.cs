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
}
