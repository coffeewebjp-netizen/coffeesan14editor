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

public partial class MainWindow : Window
{
    private readonly San14DataStore _store = new();
    private readonly FaceStore _faceStore = new();
    private readonly Dictionary<int, BitmapSource?> _officerRowFaceCache = new();
    private readonly BackupService _backupService = new();
    private readonly BankService _bankService = new();
    private readonly AiBiographyService _aiBiographyService = new();
    private readonly AiNameService _aiNameService = new();
    private AiGenerationSettings _aiSettings = AiGenerationSettingsStore.Load();
    private static readonly UTF8Encoding CsvEncoding = new(encoderShouldEmitUTF8Identifier: true);
    private NameGenerationMode _lastNamePromptMode = NameGenerationMode.AiFull;
    private bool _suppressDeckTabSelection;
    private string? _currentBankPath;
    private string? _gameDataPath;
    private byte[]? _deckBaselineBytes;
    private ICollectionView? _officerView;

    public IReadOnlyList<string> FilterColumns { get; } = new[]
    {
        "Record #", "SET", "Used", "ID", "Name", "Family", "Given", "Yomi", "FaceId", "FaceSlot", "FaceNo", "Sex", "Birth", "Death",
        "Lead", "War", "Int", "Pol", "Cha", "Traits", "Tactics", "Formation", "Doctrine", "Policy",
        "Policy Lv", "Voice", "Relations", "Bio"
    };

    public ObservableCollection<OfficerFilter> ActiveFilters { get; } = new();

    public IReadOnlyList<LookupOption> GenderOptions { get; } = San14Lookup.GenderOptions();

    public IReadOnlyList<LookupOption> VoiceToneOptions { get; } = San14Lookup.VoiceToneOptions();

    public IReadOnlyList<LookupOption> TraitOptions { get; } = San14Lookup.TraitOptions();

    public IReadOnlyList<LookupOption> TacticOptions { get; } = San14Lookup.TacticOptions();

    public IReadOnlyList<LookupOption> DoctrineOptions { get; } = San14Lookup.DoctrineOptions();

    public IReadOnlyList<LookupOption> PolicyOptions { get; } = San14Lookup.PolicyOptions();

    public IReadOnlyList<LookupOption> FormationOptions { get; } = San14Lookup.FormationBitOptions();

    public MainWindow()
    {
        InitializeComponent();
        SetupOfficerView();
    }

    private OfficerRecord? SelectedRecord => OfficerGrid.SelectedItem as OfficerRecord;

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        RefreshBackups();
        RefreshBanks();
        ApplyAiSettingsToUi();
        LoadDefault(openOriginalDeck: true);
    }

    private void LoadDefault_Click(object sender, RoutedEventArgs e) => LoadDefault(openOriginalDeck: false);

    private void GameData_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_gameDataPath) && File.Exists(_gameDataPath))
        {
            LoadData(_gameDataPath);
            return;
        }

        LoadDefault(openOriginalDeck: false);
    }

    private void OpenData_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open editdataex.s14",
            Filter = "San14 edit data|editdataex.s14|San14 files|*.s14|All files|*.*"
        };

        if (dialog.ShowDialog(this) == true)
        {
            LoadData(dialog.FileName);
        }
    }


    private void Save_Click(object sender, RoutedEventArgs e) => SaveCurrentDeck_Click(sender, e);







    private void LoadDeckBytes(byte[] bytes)
    {
        _store.LoadBankBytes(bytes);
        _deckBaselineBytes = bytes.ToArray();
    }

    private bool HasUnsavedDeckChanges()
    {
        if (_deckBaselineBytes is null) return false;
        return !_store.ToBytes().AsSpan().SequenceEqual(_deckBaselineBytes);
    }































    private void OfficerGrid_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        DetailPanel.DataContext = SelectedRecord;
        if (SelectedRecord is not null) TargetOfficerIdBox.Text = SelectedRecord.Id.ToString();
        UpdateSelectedFace();
    }

    private void OfficerGrid_CellEditEnding(object sender, System.Windows.Controls.DataGridCellEditEndingEventArgs e)
    {
        Dispatcher.BeginInvoke(UpdateSelectedFace);
    }

    private void LoadDefault(bool openOriginalDeck)
    {
        try
        {
            var faceRoot = FaceStore.FindDefaultFaceRoot();
            if (faceRoot is not null)
            {
                LoadFaces(faceRoot);
            }

            var editData = San14DataStore.FindDefaultEditDataPath();
            if (editData is null)
            {
                SetStatus("Default editdataex.s14 was not found.");
                return;
            }

            LoadData(editData);
            if (!openOriginalDeck) return;

            var original = EnsureOriginalDeckSnapshot();
            var bytes = _bankService.LoadBank(original);
            LoadDeckBytes(bytes);
            _currentBankPath = original.Path;
            BankNameTextBox.Text = original.Name;
            RefreshBanks(original.Path);
            RefreshRecordView($"Opened protected baseline {original.Name}. Create Deck 2 (or later) to edit.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }


    private void LoadData(string path)
    {
        _store.Load(path);
        _gameDataPath = path;
        _currentBankPath = null;
        RefreshBanks();
        SetupOfficerView();
        EditPathText.Text = $"GAME DATA: {path}";
        var firstUsed = _store.Records.FirstOrDefault(x => x.IsUsed);
        if (firstUsed is not null)
        {
            OfficerGrid.SelectedItem = firstUsed;
        }

        var used = _store.Records.Count(x => x.IsUsed);
        SetStatus($"Viewing GAME DATA (read only): {used}/{San14Constants.RecordCount} records.");
    }



    private static void ApplyReading(OfficerRecord record, string reading)
    {
        record.Reading1 = TakeText(reading, 0, San14Constants.ReadingTextChars);
        record.Reading2 = TakeText(reading, San14Constants.ReadingTextChars, San14Constants.ReadingTextChars);
    }

    private static string TakeText(string value, int start, int count)
    {
        if (start >= value.Length)
        {
            return string.Empty;
        }

        return value.Substring(start, Math.Min(count, value.Length - start));
    }



    private void RefreshRecordView(string status)
    {
        SetupOfficerView();
        OfficerGrid.Items.Refresh();
        var firstUsed = _store.Records.FirstOrDefault(x => x.IsUsed);
        if (firstUsed is not null)
        {
            OfficerGrid.SelectedItem = firstUsed;
            OfficerGrid.ScrollIntoView(firstUsed);
        }
        else
        {
            OfficerGrid.SelectedIndex = _store.Records.Count > 0 ? 0 : -1;
        }

        var used = _store.Records.Count(x => x.IsUsed);
        UpdateSelectedFace();
        SetStatus($"{status} Loaded {used}/{San14Constants.RecordCount} records.");
    }

    private void SetStatus(string message)
    {
        StatusText.Text = message;
    }

    private void SetBusy(bool isBusy, string? message = null)
    {
        BusyProgress.Visibility = isBusy ? Visibility.Visible : Visibility.Collapsed;
        if (!string.IsNullOrWhiteSpace(message))
        {
            SetStatus(message);
        }
    }

    private void SetupOfficerView()
    {
        _officerView = CollectionViewSource.GetDefaultView(_store.Records);
        _officerView.Filter = item => item is OfficerRecord record && MatchesAllFilters(record);
        OfficerGrid.ItemsSource = _officerView;
        _officerView.Refresh();
        UpdateVisibleCount();
    }





















    private void ShowError(Exception ex)
    {
        SetStatus(ex.Message);
        WpfMessageBox.Show(this, ex.Message, "San14 Officer Tool", MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
public sealed record OfficerFilter(string Column, string Query)
{
    public string Display => $"{Column}: {Query}";
}
