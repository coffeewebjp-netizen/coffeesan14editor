using System.Windows;
using San14OfficerTool.Services;

namespace San14OfficerTool;

public partial class FormationSelectDialog : Window
{
    private readonly List<FormationChoice> _choices;
    private readonly int _preservedMask;

    public FormationSelectDialog(IEnumerable<LookupOption> options, int currentMask)
    {
        InitializeComponent();
        _choices = options
            .Where(x => x.Id != 0)
            .Select(x => new FormationChoice(x.Id, x.Display, (currentMask & x.Id) != 0))
            .ToList();
        var editableMask = _choices.Aggregate(0, (mask, choice) => mask | choice.Id);
        _preservedMask = currentMask & ~editableMask;
        FormationList.ItemsSource = _choices;
    }

    public int SelectedMask => _preservedMask | _choices.Where(x => x.IsChecked).Aggregate(0, (mask, x) => mask | x.Id);

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}

internal sealed class FormationChoice
{
    public FormationChoice(int id, string display, bool isChecked)
    {
        Id = id;
        Display = display;
        IsChecked = isChecked;
    }

    public int Id { get; }

    public string Display { get; }

    public bool IsChecked { get; set; }
}
