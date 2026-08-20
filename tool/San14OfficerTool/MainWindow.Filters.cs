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
}
