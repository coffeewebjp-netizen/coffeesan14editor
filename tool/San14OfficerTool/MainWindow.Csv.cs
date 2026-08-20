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
}
