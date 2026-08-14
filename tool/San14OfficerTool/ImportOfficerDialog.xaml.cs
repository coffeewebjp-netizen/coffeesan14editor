using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using San14OfficerTool.Models;
using San14OfficerTool.Services;

namespace San14OfficerTool;

public partial class ImportOfficerDialog : Window
{
    private readonly BankService _bankService;
    private List<OfficerRecord> _records = new();

    internal ImportOfficerDialog(BankService bankService, IReadOnlyList<OfficerBankInfo> banks, string? currentBankPath)
    {
        InitializeComponent();
        _bankService = bankService;
        SourceDeckCombo.ItemsSource = banks
            .Where(x => !string.Equals(x.Path, currentBankPath, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (SourceDeckCombo.Items.Count > 0) SourceDeckCombo.SelectedIndex = 0;
    }

    public OfficerRecord? SelectedOfficer => OfficerList.SelectedItem as OfficerRecord;

    internal OfficerBankInfo? SelectedDeck => SourceDeckCombo.SelectedItem as OfficerBankInfo;

    private void SourceDeckCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SelectedDeck is null)
        {
            _records.Clear();
            OfficerList.ItemsSource = null;
            return;
        }

        _records = FamilyPrototypeService.ParseBank(_bankService.LoadBank(SelectedDeck))
            .Where(x => x.IsUsed)
            .OrderBy(x => x.FamilyName).ThenBy(x => x.GivenName)
            .ToList();
        ApplyFilter();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ClearSearchButton.IsEnabled = !string.IsNullOrWhiteSpace(SearchBox.Text);
        ApplyFilter();
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        SearchBox.Focus();
    }

    private void ApplyFilter()
    {
        if (OfficerList is null) return;
        var query = (SearchBox?.Text ?? string.Empty).Trim();
        OfficerList.ItemsSource = string.IsNullOrWhiteSpace(query)
            ? _records
            : _records.Where(x =>
                x.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                x.Reading.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        if (OfficerList.Items.Count > 0) OfficerList.SelectedIndex = 0;
    }

    private void OfficerList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => Confirm();

    private void Import_Click(object sender, RoutedEventArgs e) => Confirm();

    private void Confirm()
    {
        if (SelectedOfficer is null)
        {
            System.Windows.MessageBox.Show(this, "取り込む武将を選択してください。", "武将取り込み", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        DialogResult = true;
    }
}
