using System.Windows;
using San14OfficerTool.Services;

namespace San14OfficerTool;

public partial class FaceSelectDialog : Window
{
    private readonly FaceStore _faceStore;
    private readonly List<FaceSlotItem> _items;

    internal FaceSelectDialog(FaceStore faceStore, int? currentSlot)
    {
        InitializeComponent();
        _faceStore = faceStore;
        _items = BuildItems(faceStore);
        FaceGrid.ItemsSource = _items;

        if (currentSlot is not null)
        {
            FaceGrid.SelectedItem = _items.FirstOrDefault(x => x.Slot == currentSlot.Value);
        }

        FaceGrid.SelectedItem ??= _items.FirstOrDefault();
        if (FaceGrid.SelectedItem is not null)
        {
            FaceGrid.ScrollIntoView(FaceGrid.SelectedItem);
        }
    }

    public int? SelectedSlot => (FaceGrid.SelectedItem as FaceSlotItem)?.Slot;

    private static List<FaceSlotItem> BuildItems(FaceStore faceStore)
    {
        var maxSlot = Math.Max(
            faceStore.Names.Count,
            faceStore.OccupiedSlots.Count == 0 ? 0 : faceStore.OccupiedSlots.Max() + 1);
        maxSlot = Math.Max(maxSlot, 1000);

        var items = new List<FaceSlotItem>();
        for (var slot = 0; slot < maxSlot; slot++)
        {
            var name = faceStore.GetName(slot);
            var hasPreview = faceStore.HasPreview(slot);
            if (!faceStore.OccupiedSlots.Contains(slot) && !hasPreview && string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            items.Add(new FaceSlotItem(slot, name, hasPreview));
        }

        return items;
    }

    private void FilterBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        ClearFilterButton.IsEnabled = !string.IsNullOrWhiteSpace(FilterBox.Text);
        var query = Normalize(FilterBox.Text);
        var filtered = string.IsNullOrWhiteSpace(query)
            ? _items
            : _items.Where(x => x.SearchText.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        FaceGrid.ItemsSource = filtered;
        FaceGrid.SelectedItem = filtered.FirstOrDefault();
    }

    private void ClearFilter_Click(object sender, RoutedEventArgs e)
    {
        FilterBox.Clear();
        FilterBox.Focus();
    }

    private void FaceGrid_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        UpdatePreview();
    }

    private void FaceGrid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        Confirm();
    }

    private void Select_Click(object sender, RoutedEventArgs e)
    {
        Confirm();
    }

    private void Confirm()
    {
        if (SelectedSlot is null)
        {
            System.Windows.MessageBox.Show(this, "Select a face slot.", "Select Face", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        DialogResult = true;
    }

    private void UpdatePreview()
    {
        if (FaceGrid.SelectedItem is not FaceSlotItem item)
        {
            PreviewImage.Source = null;
            FaceInfoText.Text = string.Empty;
            return;
        }

        FaceInfoText.Text = $"CG tool no {item.NoText} / file slot {item.Slot}: {item.Name} ({item.FileState})\n{_faceStore.GetPreviewPath(item.Slot)}";
        try
        {
            PreviewImage.Source = _faceStore.LoadPreview(item.Slot);
        }
        catch (Exception ex)
        {
            PreviewImage.Source = null;
            FaceInfoText.Text += $"\nPreview failed: {ex.Message}";
        }
    }

    private static string Normalize(string value)
    {
        return value.Trim().Replace(" ", string.Empty, StringComparison.Ordinal).Replace("_", string.Empty, StringComparison.Ordinal);
    }
}

internal sealed class FaceSlotItem
{
    public FaceSlotItem(int slot, string name, bool hasPreview)
    {
        Slot = slot;
        Name = name;
        HasPreview = hasPreview;
        NoText = (slot + 1).ToString("D4");
        FileState = hasPreview ? "exists" : "missing";
        SearchText = $"{NoText}{slot}{Normalize(name)}";
    }

    public int Slot { get; }

    public string NoText { get; }

    public string Name { get; }

    public bool HasPreview { get; }

    public string FileState { get; }

    public string SearchText { get; }

    private static string Normalize(string value)
    {
        return value.Trim().Replace(" ", string.Empty, StringComparison.Ordinal).Replace("_", string.Empty, StringComparison.Ordinal);
    }
}