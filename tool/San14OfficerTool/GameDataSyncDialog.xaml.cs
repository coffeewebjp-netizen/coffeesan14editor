using System.Windows;

namespace San14OfficerTool;

public partial class GameDataSyncDialog : Window
{
    public IReadOnlyList<GameDataSyncChange> Changes { get; }
    public string Summary { get; }

    public GameDataSyncDialog(IReadOnlyList<GameDataSyncChange> changes)
    {
        InitializeComponent();
        Changes = changes;
        var updates = changes.Count(x => x.Action == "Update");
        var additions = changes.Count(x => x.Action == "Add");
        Summary = $"{changes.Count} changes: {updates} updates / {additions} additions";
        DataContext = this;
    }

    private void Apply_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}

public sealed record GameDataSyncChange(string Action, int Id, string Name, string Description);