using System.Windows;

namespace San14OfficerTool;

public partial class NewDeckDialog : Window
{
    internal NewDeckDialog(string defaultName)
    {
        InitializeComponent();
        DeckNameBox.Text = defaultName;
        DeckNameBox.SelectAll();
        DeckNameBox.Focus();
    }

    public string DeckName => DeckNameBox.Text.Trim();

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(DeckName))
        {
            System.Windows.MessageBox.Show(this, "デッキ名を入力してください。", "新しいデッキ", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        DialogResult = true;
    }
}
