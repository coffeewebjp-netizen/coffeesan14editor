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
}
