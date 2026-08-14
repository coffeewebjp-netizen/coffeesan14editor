using System.Windows;
using San14OfficerTool.Models;

namespace San14OfficerTool;

public partial class NewOfficerDialog : Window
{
    private readonly List<OfficerTemplateItem> _items;

    public NewOfficerDialog(IEnumerable<OfficerRecord> records, OfficerRecord? current)
    {
        InitializeComponent();
        _items = records
            .Where(x => x.IsUsed)
            .Select(x => new OfficerTemplateItem(x))
            .ToList();

        TemplateList.ItemsSource = _items;
        if (current is not null)
        {
            TemplateList.SelectedItem = _items.FirstOrDefault(x => ReferenceEquals(x.Record, current));
        }

        TemplateList.SelectedItem ??= _items.FirstOrDefault();
    }

    public OfficerRecord? SelectedTemplate => (TemplateList.SelectedItem as OfficerTemplateItem)?.Record;

    public string EnteredFamilyName => FamilyBox.Text.Trim();

    public string EnteredGivenName => GivenBox.Text.Trim();

    public string EnteredExtraName => ExtraBox.Text.Trim();

    public string EnteredReading => ReadingBox.Text.Trim();

    private void FilterBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        ClearFilterButton.IsEnabled = !string.IsNullOrWhiteSpace(FilterBox.Text);
        var query = Normalize(FilterBox.Text);
        var filtered = string.IsNullOrWhiteSpace(query)
            ? _items
            : _items.Where(x => x.SearchText.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        TemplateList.ItemsSource = filtered;
        TemplateList.SelectedItem = filtered.FirstOrDefault();
    }

    private void ClearFilter_Click(object sender, RoutedEventArgs e)
    {
        FilterBox.Clear();
        FilterBox.Focus();
    }

    private void TemplateList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        Confirm();
    }

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        Confirm();
    }

    private void Confirm()
    {
        if (SelectedTemplate is null)
        {
            System.Windows.MessageBox.Show(this, "Select a template officer.", "New Officer", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        DialogResult = true;
    }

    private static string Normalize(string value)
    {
        return value.Trim().Replace(" ", string.Empty, StringComparison.Ordinal).Replace("_", string.Empty, StringComparison.Ordinal);
    }
}

internal sealed class OfficerTemplateItem
{
    public OfficerTemplateItem(OfficerRecord record)
    {
        Record = record;
        Display = $"{record.DisplayName} / {record.Reading} / ID {record.Id} / row {record.RecordIndex}";
        SearchText = Normalize($"{record.DisplayName} {record.Reading} {record.Id} {record.RecordIndex} {record.FamilyName} {record.GivenName}");
    }

    public OfficerRecord Record { get; }

    public string Display { get; }

    public string SearchText { get; }

    private static string Normalize(string value)
    {
        return value.Trim().Replace(" ", string.Empty, StringComparison.Ordinal).Replace("_", string.Empty, StringComparison.Ordinal);
    }
}