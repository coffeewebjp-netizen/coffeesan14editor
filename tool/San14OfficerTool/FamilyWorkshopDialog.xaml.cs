using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using San14OfficerTool.Models;
using San14OfficerTool.Services;
using WpfComboBox = System.Windows.Controls.ComboBox;
using WpfComboBoxItem = System.Windows.Controls.ComboBoxItem;
using WpfMessageBox = System.Windows.MessageBox;
using WpfTextBox = System.Windows.Controls.TextBox;

namespace San14OfficerTool;

public partial class FamilyWorkshopDialog : Window
{
    private readonly San14DataStore _store;
    private readonly BankService _bankService;
    private readonly FaceStore _faceStore;
    private readonly AiNameService _nameService;
    private readonly AiBiographyService _biographyService;
    private readonly AiGenerationSettings _aiSettings;
    private readonly ObservableCollection<GeneratedFamilyItem> _generated = new();
    private OfficerRecord? _initialRecord;
    private bool _servicesReady;
    private static readonly byte[] FemaleVoiceTones = { 10, 11, 12, 13 };
    private static readonly byte[] MaleVoiceTones = { 2, 3, 4, 5, 6, 7, 8, 9 };

    public IReadOnlyList<FamilyPolicyChoice> FamilyPolicyChoices { get; } = San14Lookup.PolicyOptions()
        .Where(x => x.Id != 0)
        .Select(x => new FamilyPolicyChoice(
            x.Id,
            x.Display,
            FamilyGenerationLookup.PolicyDescription(x.Id),
            FamilyGenerationLookup.IsSpecialPolicy(x.Id)))
        .ToList();

    public ObservableCollection<FamilyTraitChoice> FamilyTraitChoices { get; } = new();

    internal FamilyWorkshopDialog(
        San14DataStore store,
        BankService bankService,
        FaceStore faceStore,
        AiNameService nameService,
        AiBiographyService biographyService,
        AiGenerationSettings aiSettings,
        OfficerRecord? initialRecord)
    {
        InitializeComponent();
        _store = store;
        _bankService = bankService;
        _faceStore = faceStore;
        _nameService = nameService;
        _biographyService = biographyService;
        _aiSettings = aiSettings;
        _initialRecord = initialRecord;
        _servicesReady = true;
        LoadFamilyTraitChoices();
        GeneratedGrid.ItemsSource = _generated;
        RefreshAll();
        RefreshFirstFacePreview();
    }

    public bool HasChanges { get; private set; }

    public string ChangeSummary { get; private set; } = "No prototype changes were made.";

    private IReadOnlyList<OfficerRecord> UsedRecords => _store.Records.Where(x => x.IsUsed).ToList();

    private void RefreshAll()
    {
        var records = UsedRecords;
        var choices = records.Select(x => new OfficerChoice(x)).ToList();
        var selectedId = _initialRecord?.Id ?? (RelationOfficerCombo.SelectedItem as OfficerChoice)?.Record.Id;

        RelationOfficerCombo.ItemsSource = choices;
        ParentCombo.ItemsSource = choices;
        TemplateCombo.ItemsSource = choices;
        TransferOfficerCombo.ItemsSource = choices;
        TargetBankCombo.ItemsSource = _bankService.ListBanks();

        var selected = choices.FirstOrDefault(x => x.Record.Id == selectedId) ?? choices.FirstOrDefault();
        RelationOfficerCombo.SelectedItem = selected;
        ParentCombo.SelectedItem = selected;
        TemplateCombo.SelectedItem = selected;
        TransferOfficerCombo.SelectedItem = selected;
        if (TargetBankCombo.Items.Count > 0) TargetBankCombo.SelectedIndex = 0;

        if (selected is not null)
        {
            var defaultBirth = Math.Clamp(selected.Record.BirthYear + 18, 1, byte.MaxValue);
            FirstBirthBox.Text = defaultBirth.ToString();
            FirstFaceBox.Text = Math.Max(0, (selected.Record.AddFaceSlot ?? -1) + 1).ToString();
            PolicyCombo.SelectedValue = selected.Record.PolicyId;
        }

        UpdateGeneratedFamilyFields();
        RefreshRelationChoices(selected?.Record);
    }

    private void FirstFaceBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_servicesReady || FirstFacePreviewImage is null || FirstFacePreviewText is null) return;
        RefreshFirstFacePreview();
    }

    private void RefreshFirstFacePreview()
    {
        if (!int.TryParse(FirstFaceBox.Text.Trim(), out var slot) || slot < 0)
        {
            FirstFacePreviewImage.Source = null;
            FirstFacePreviewText.Text = "Enter a valid non-negative FACE slot.";
            return;
        }

        try
        {
            FirstFacePreviewImage.Source = _faceStore.LoadListPreview(slot);
            var faceName = _faceStore.GetName(slot);
            var nameText = string.IsNullOrWhiteSpace(faceName) ? "(no registered face name)" : faceName;
            var status = _faceStore.HasPreview(slot)
                ? "Preview loaded."
                : "Preview file not found. Open ADD_FACE in the main window.";
            FirstFacePreviewText.Text = $"First FACE slot {slot}\n{nameText}\n{status}";
        }
        catch (Exception ex)
        {
            FirstFacePreviewImage.Source = null;
            FirstFacePreviewText.Text = $"First FACE slot {slot}\nPreview error: {ex.Message}";
        }
    }

    private void GenerationSourceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateGeneratedFamilyFields();
        if (sender == TemplateCombo && TemplateCombo.SelectedItem is OfficerChoice template && PolicyCombo is not null)
        {
            PolicyCombo.SelectedValue = template.Record.PolicyId;
        }
    }

    private void FamilyNameSourceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateGeneratedFamilyFields();
    }

    private void UpdateGeneratedFamilyFields()
    {
        if (FamilyNameSourceCombo is null || GeneratedFamilyNameBox is null || GeneratedFamilyYomiBox is null) return;
        var mode = (FamilyNameSourceCombo.SelectedItem as WpfComboBoxItem)?.Tag?.ToString() ?? "parent";
        if (string.Equals(mode, "manual", StringComparison.OrdinalIgnoreCase)) return;

        var source = string.Equals(mode, "template", StringComparison.OrdinalIgnoreCase)
            ? (TemplateCombo.SelectedItem as OfficerChoice)?.Record
            : (ParentCombo.SelectedItem as OfficerChoice)?.Record;
        if (source is null) return;

        GeneratedFamilyNameBox.Text = source.FamilyName;
        GeneratedFamilyYomiBox.Text = AiNameService.SuggestFamilyReading(source);
    }
    private void LoadFamilyTraitChoices()
    {
        foreach (var option in San14Lookup.TraitOptions().Where(x => x.Id != 0))
        {
            FamilyTraitChoices.Add(new FamilyTraitChoice(
                option.Id,
                option.Display,
                FamilyGenerationLookup.TraitDescription(option.Display)));
        }
    }

    private void RelationOfficerCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshRelationChoices((RelationOfficerCombo.SelectedItem as OfficerChoice)?.Record);
    }

    private void RefreshRelationChoices(OfficerRecord? record)
    {
        if (FatherCombo is null || record is null)
        {
            if (FamilyViewBox is not null) FamilyViewBox.Text = "Select an officer.";
            return;
        }

        var options = new List<RelationChoice> { new(0, "(none)") };
        options.AddRange(UsedRecords
            .Where(x => x.Id != record.Id)
            .OrderBy(x => x.FamilyName).ThenBy(x => x.GivenName).ThenBy(x => x.BirthYear)
            .Select(x => new RelationChoice(x.Id, $"{x.DisplayName} / born {x.BirthYear} / ID {x.Id}")));

        SetRelationCombo(FatherCombo, options, record.FatherId);
        SetRelationCombo(MotherCombo, options, record.MotherId);
        SetRelationCombo(SpouseCombo, options, record.SpouseId);
        SetRelationCombo(SwornCombo, options, record.SwornSiblingId);
        SetRelationCombo(Relation1Combo, options, record.RelationId1);
        FamilyViewBox.Text = FamilyPrototypeService.BuildFamilySummary(record, UsedRecords);
    }

    private static void SetRelationCombo(WpfComboBox combo, IReadOnlyList<RelationChoice> options, int id)
    {
        combo.ItemsSource = options;
        combo.SelectedValue = options.Any(x => x.Id == id) ? id : 0;
    }

    private void ApplyRelationships_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var record = (RelationOfficerCombo.SelectedItem as OfficerChoice)?.Record
                ?? throw new InvalidOperationException("Select an officer.");
            var fatherId = SelectedRelationId(FatherCombo);
            var motherId = SelectedRelationId(MotherCombo);
            var spouseId = SelectedRelationId(SpouseCombo);
            var swornId = SelectedRelationId(SwornCombo);
            var relationId = SelectedRelationId(Relation1Combo);
            var children = UsedRecords.Where(x => x.FatherId == record.Id || x.MotherId == record.Id).Select(x => x.Id).ToHashSet();
            if (children.Contains(fatherId) || children.Contains(motherId))
            {
                throw new InvalidOperationException("A direct child cannot be assigned as this officer's parent.");
            }

            var oldSpouseId = record.SpouseId;
            if (oldSpouseId != 0 && oldSpouseId != spouseId)
            {
                var oldSpouse = UsedRecords.FirstOrDefault(x => x.Id == oldSpouseId);
                if (oldSpouse?.SpouseId == record.Id) oldSpouse.SpouseId = 0;
            }

            record.FatherId = fatherId;
            record.MotherId = motherId;
            record.SpouseId = spouseId;
            record.SwornSiblingId = swornId;
            record.RelationId1 = relationId;
            if (spouseId != 0)
            {
                var spouse = UsedRecords.First(x => x.Id == spouseId);
                var spouseOldPartner = UsedRecords.FirstOrDefault(x => x.Id == spouse.SpouseId && x.Id != record.Id);
                if (spouseOldPartner?.SpouseId == spouse.Id) spouseOldPartner.SpouseId = 0;
                spouse.SpouseId = record.Id;
            }

            MarkChanged($"Updated relationships for {record.DisplayName}.");
            RefreshRelationChoices(record);
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private async void GenerateFamily_Click(object sender, RoutedEventArgs e)
    {
        var snapshot = _store.ToBytes();
        try
        {
            var parent = (ParentCombo.SelectedItem as OfficerChoice)?.Record
                ?? throw new InvalidOperationException("Select a parent.");
            var template = (TemplateCombo.SelectedItem as OfficerChoice)?.Record
                ?? throw new InvalidOperationException("Select a template officer.");
            var count = ReadInt(ChildCountBox, "Count", 1, 40);
            var firstBirth = ReadInt(FirstBirthBox, "First birth year", 1, byte.MaxValue);
            var interval = ReadInt(BirthIntervalBox, "Year interval", 0, 30);
            var variance = ReadInt(StatVarianceBox, "Stat variance", 0, 100);
            var traitMutation = ReadInt(TraitMutationBox, "Trait mutation", 0, 100);
            var policyId = SelectedRelationId(PolicyCombo);
            if (policyId is < 1 or > byte.MaxValue)
            {
                throw new InvalidOperationException("Select a policy.");
            }
            var fixedTraitIds = FamilyTraitChoices
                .Where(x => x.IsFixed)
                .Select(x => x.Id)
                .Distinct()
                .ToList();
            var randomTraitIds = FamilyTraitChoices
                .Where(x => x.IsRandom && !x.IsFixed)
                .Select(x => x.Id)
                .Distinct()
                .ToList();
            if (RandomTraitsCheck.IsChecked == true && fixedTraitIds.Count > 5)
            {
                throw new InvalidOperationException("Fixed traits cannot exceed the five available trait slots.");
            }
            var relationPoolCount = ReadInt(RelationPoolCountBox, "親愛候補プール", 1, 8);
            var firstFace = ReadInt(FirstFaceBox, "First FACE slot", 0, ushort.MaxValue - San14Constants.CustomFaceBase);
            var gender = int.Parse(((WpfComboBoxItem)ChildGenderCombo.SelectedItem).Tag?.ToString() ?? "1");
            var familyName = GeneratedFamilyNameBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(familyName) || familyName.Length > San14Constants.NameTextChars)
            {
                throw new InvalidOperationException($"Family name must be 1 to {San14Constants.NameTextChars} characters.");
            }

            var familyYomi = NormalizeKatakana(GeneratedFamilyYomiBox.Text);
            if (string.IsNullOrWhiteSpace(familyYomi))
            {
                throw new InvalidOperationException("Enter the family yomi in katakana. It is needed to build correct readings.");
            }
            var emptyCount = _store.Records.Count(x => !x.IsUsed);
            if (emptyCount < count)
            {
                throw new InvalidOperationException($"The current deck has only {emptyCount} empty slots; {count} are required.");
            }

            var lastBirth = firstBirth + ((count - 1) * interval);
            if (lastBirth > byte.MaxValue)
            {
                throw new InvalidOperationException($"The final birth year would be {lastBirth}; the mapped field supports up to {byte.MaxValue}.");
            }

            var answer = WpfMessageBox.Show(
                this,
                $"Create {count} {(gender == 1 ? "daughters" : "sons")} of {parent.DisplayName}?\n\n" +
                $"Family: {familyName} ({familyYomi})\nPolicy: {San14Lookup.PolicyName(policyId)} / Level: {(RandomPolicyLevelCheck.IsChecked == true ? "random 1-5" : "template")}\nBirth years: {firstBirth}..{lastBirth}\nStat variance: ±{variance}\nFACE slots: {firstFace}..{firstFace + count - 1}",
                "Generate family prototype",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            SetGenerateBusy(true, "Preparing family records...");
            _generated.Clear();
            var created = new List<OfficerRecord>();
            for (var i = 0; i < count; i++)
            {
                GenerateStatusText.Text = $"Creating {i + 1}/{count}...";
                await System.Windows.Threading.Dispatcher.Yield();
                var child = _store.AddFromTemplate(template);
                child.FatherId = parent.GenderCode == 0 ? parent.Id : 0;
                child.MotherId = parent.GenderCode == 1 ? parent.Id : 0;
                child.SpouseId = 0;
                child.SwornSiblingId = 0;
                child.RelationId1 = 0;
                child.GenderCode = (byte)gender;
                child.FamilyName = familyName;
                child.Biography = string.Empty;
                ApplyReading(child, familyYomi);
                if (RandomVoiceCheck.IsChecked == true)
                {
                    var voices = gender == 1 ? FemaleVoiceTones : MaleVoiceTones;
                    child.VoiceTone = voices[Random.Shared.Next(voices.Length)];
                }
                child.BirthYear = (byte)(firstBirth + (i * interval));
                var lifeSpan = template.LifeSpan > 0 ? template.LifeSpan : 70;
                child.DeathYear = Math.Min(ushort.MaxValue, child.BirthYear + lifeSpan - 1);
                child.AddFaceSlot = firstFace + i;
                child.PolicyId = (byte)policyId;
                if (RandomPolicyLevelCheck.IsChecked == true)
                {
                    child.PolicyLevel = (byte)Random.Shared.Next(1, 6);
                }
                ApplyStatVariance(child, variance);
                ApplyTraitMutation(child, traitMutation);
                if (RandomTraitsCheck.IsChecked == true)
                {
                    ApplyFixedAndRandomTraits(child, fixedTraitIds, randomTraitIds);
                }

                var nameMode = AiNamesCheck.IsChecked == true
                    ? NameGenerationMode.AiGivenOnly
                    : NameGenerationMode.GivenOnly;
                var generated = await _nameService.GenerateAsync(
                    child,
                    _faceStore.GetName(child.AddFaceSlot),
                    UsedRecords,
                    mode: nameMode,
                    aiSettings: _aiSettings,
                    givenReadingOnly: true);
                child.FamilyName = familyName;
                child.GivenName = generated.GivenName;
                ApplyReading(child, familyYomi + generated.Reading);
                var source = AiNamesCheck.IsChecked == true ? _nameService.LastGenerationSource : "local";

                created.Add(child);
                _generated.Add(new GeneratedFamilyItem(child, source));
            }

            if (RandomRelationCheck.IsChecked == true)
            {
                foreach (var child in created)
                {
                    var candidates = BuildBondCandidates(child, parent, relationPoolCount);
                    if (candidates.Count > 0)
                    {
                        child.RelationId1 = candidates[Random.Shared.Next(candidates.Count)].Id;
                    }
                }
            }

            if (RandomSwornSiblingCheck.IsChecked == true && created.Count > 1)
            {
                AssignRandomSwornSiblings(created);
            }

            if (BiographyCheck.IsChecked == true)
            {
                for (var i = 0; i < created.Count; i++)
                {
                    var child = created[i];
                    GenerateStatusText.Text = $"Generating biography {i + 1}/{created.Count} for {child.DisplayName}...";
                    await System.Windows.Threading.Dispatcher.Yield();
                    var familyContext = $"{familyName} family, parent {parent.DisplayName}, child {(gender == 1 ? "daughter" : "son")} #{i + 1}, birth {child.BirthYear}, FACE {child.AddFaceSlot}.";
                    child.Biography = await _biographyService.GenerateAsync(
                        child,
                        _faceStore.GetName(child.AddFaceSlot),
                        UsedRecords,
                        aiSettings: _aiSettings,
                        generationContext: familyContext,
                        variationIndex: i);
                }
            }

            _initialRecord = created.FirstOrDefault();
            MarkChanged($"Created {created.Count} family officers for {parent.DisplayName}. Save the current bank to keep them.");
            GenerateStatusText.Text = $"Created {created.Count} officers. Names: {_nameService.LastGenerationSource}. Biography: " +
                                      (BiographyCheck.IsChecked == true ? _biographyService.LastGenerationSource : "not generated") + ".";
            GeneratedGrid.SelectedIndex = _generated.Count > 0 ? 0 : -1;
            RefreshAllPreservingGenerated();
        }
        catch (Exception ex)
        {
            _store.LoadBankBytes(snapshot);
            _generated.Clear();
            RefreshAll();
            ShowError(new InvalidOperationException($"Family generation was rolled back: {ex.Message}", ex));
        }
        finally
        {
            SetGenerateBusy(false, GenerateStatusText.Text);
        }
    }

    private void RefreshAllPreservingGenerated()
    {
        var generated = _generated.ToList();
        RefreshAll();
        _generated.Clear();
        foreach (var item in generated) _generated.Add(item);
    }

    private void GeneratedGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GeneratedGrid.SelectedItem is not GeneratedFamilyItem item)
        {
            GeneratedFaceImage.Source = null;
            GeneratedFaceText.Text = "Select a generated officer.";
            return;
        }

        try
        {
            GeneratedFaceImage.Source = _faceStore.LoadListPreview(item.Record.AddFaceSlot);
            var faceName = _faceStore.GetName(item.Record.AddFaceSlot);
            var previewStatus = _faceStore.HasPreview(item.Record.AddFaceSlot)
                ? "Preview loaded."
                : "Preview file not found. Open ADD_FACE in the main window.";
            GeneratedFaceText.Text = $"{item.Name} / {item.Yomi} / {item.Voice}\n" +
                                     $"FACE slot {item.FaceSlot}\n{faceName}\n{previewStatus}\n\n" +
                                     item.Record.Biography;
        }
        catch (Exception ex)
        {
            GeneratedFaceImage.Source = null;
            GeneratedFaceText.Text = $"FACE slot {item.FaceSlot}\nPreview error: {ex.Message}";
        }
    }

    private void CopyToDeck_Click(object sender, RoutedEventArgs e) => TransferToDeck(move: false);

    private void MoveToDeck_Click(object sender, RoutedEventArgs e) => TransferToDeck(move: true);

    private void TransferToDeck(bool move)
    {
        try
        {
            var source = (TransferOfficerCombo.SelectedItem as OfficerChoice)?.Record
                ?? throw new InvalidOperationException("Select a source officer.");
            var bank = TargetBankCombo.SelectedItem as OfficerBankInfo
                ?? throw new InvalidOperationException("Select a target deck.");
            var verb = move ? "Move" : "Copy";
            var answer = WpfMessageBox.Show(
                this,
                $"{verb} {source.DisplayName} to deck '{bank.Name}'?\n\nThe target deck will be backed up before it is changed.",
                $"{verb} officer",
                MessageBoxButton.YesNo,
                move ? MessageBoxImage.Warning : MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            var result = FamilyPrototypeService.CopyToBank(source, UsedRecords, _bankService.LoadBank(bank));
            var backupPath = bank.Path + $".bak_{DateTime.Now:yyyyMMdd_HHmmss}";
            File.Copy(bank.Path, backupPath, overwrite: false);
            _bankService.SaveBank(bank.Name, result.TargetBytes);

            if (move)
            {
                var removedId = source.Id;
                FamilyPrototypeService.RemoveIncomingRelations(_store.Records, removedId);
                _store.Delete(source);
            }

            var warnings = result.Warnings.Count == 0
                ? "All mapped relationships were preserved."
                : "Relationship warnings:\n- " + string.Join("\n- ", result.Warnings);
            TransferStatusBox.Text = $"{verb} completed.\nTarget: {bank.Name}, row {result.TargetIndex}, ID {San14Constants.ExpectedOfficerId(result.TargetIndex)}\n" +
                                     $"Backup: {backupPath}\n{warnings}" +
                                     (move ? "\nThe source was removed from the current editor. Save the current bank to commit that removal." : string.Empty);
            MarkChanged($"{verb}d {source.DisplayName} to {bank.Name}.");
            _initialRecord = null;
            RefreshAll();
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private List<OfficerRecord> BuildBondCandidates(OfficerRecord child, OfficerRecord parent, int poolCount)
    {
        return UsedRecords
            .Where(x => x.Id != child.Id && x.Id != child.SpouseId)
            .Select(x => new
            {
                Record = x,
                Score = Random.Shared.Next(100)
                    + (x.FamilyName == child.FamilyName && !string.IsNullOrWhiteSpace(child.FamilyName) ? 40 : 0)
                    + (Math.Abs(x.BirthYear - child.BirthYear) <= 5 ? 20 : 0)
                    + (x.Id == parent.Id ? 15 : 0)
                    + (x.Charm >= 90 ? 10 : 0)
            })
            .OrderByDescending(x => x.Score)
            .Take(Math.Max(1, poolCount))
            .Select(x => x.Record)
            .ToList();
    }

    private static void AssignRandomSwornSiblings(IReadOnlyList<OfficerRecord> created)
    {
        var shuffled = created.OrderBy(_ => Random.Shared.Next()).ToList();
        for (var i = 0; i + 1 < shuffled.Count; i += 2)
        {
            var first = shuffled[i];
            var second = shuffled[i + 1];
            first.SwornSiblingId = second.Id;
            second.SwornSiblingId = first.Id;
        }
    }

    private void ApplyStatVariance(OfficerRecord record, int variance)
    {
        if (variance == 0) return;
        record.Leadership = Vary(record.Leadership, variance);
        record.War = Vary(record.War, variance);
        record.Intelligence = Vary(record.Intelligence, variance);
        record.Politics = Vary(record.Politics, variance);
        record.Charm = Vary(record.Charm, variance);
    }

    private static byte Vary(byte value, int variance) =>
        (byte)Math.Clamp(value + Random.Shared.Next(-variance, variance + 1), 1, 100);

    private void ApplyTraitMutation(OfficerRecord record, int percent)
    {
        if (percent == 0) return;
        var donors = UsedRecords.Where(x => x.Id != record.Id).ToList();
        if (donors.Count == 0) return;
        var donor = donors[Random.Shared.Next(donors.Count)];
        if (Roll(percent)) record.Trait1 = donor.Trait1;
        if (Roll(percent)) record.Trait2 = donor.Trait2;
        if (Roll(percent)) record.Trait3 = donor.Trait3;
        if (Roll(percent)) record.Trait4 = donor.Trait4;
        if (Roll(percent)) record.Trait5 = donor.Trait5;
        if (Roll(percent)) record.Tactic1 = donor.Tactic1;
        if (Roll(percent)) record.Tactic2 = donor.Tactic2;
        if (Roll(percent)) record.Tactic3 = donor.Tactic3;
        if (Roll(percent)) record.Tactic4 = donor.Tactic4;
        if (Roll(percent)) record.Tactic5 = donor.Tactic5;
        if (Roll(percent)) record.Tactic6 = donor.Tactic6;
        if (Roll(percent)) record.Tactic7 = donor.Tactic7;
        if (Roll(percent)) record.Tactic8 = donor.Tactic8;
        if (Roll(percent)) record.Tactic9 = donor.Tactic9;
        if (Roll(percent)) record.Tactic10 = donor.Tactic10;
    }

    private static void ApplyFixedAndRandomTraits(
        OfficerRecord record,
        IReadOnlyList<int> fixedTraits,
        IReadOnlyList<int> randomPool)
    {
        var picks = fixedTraits
            .Take(5)
            .Concat(randomPool
                .Except(fixedTraits)
                .OrderBy(_ => Random.Shared.Next())
                .Take(Math.Max(0, 5 - fixedTraits.Count)))
            .Take(5)
            .ToArray();

        record.Trait1 = picks.ElementAtOrDefault(0);
        record.Trait2 = picks.ElementAtOrDefault(1);
        record.Trait3 = picks.ElementAtOrDefault(2);
        record.Trait4 = picks.ElementAtOrDefault(3);
        record.Trait5 = picks.ElementAtOrDefault(4);
    }

    private static bool Roll(int percent) => Random.Shared.Next(100) < percent;

    private static int ReadInt(WpfTextBox box, string label, int min, int max)
    {
        if (!int.TryParse(box.Text.Trim(), out var value) || value < min || value > max)
        {
            throw new InvalidOperationException($"{label} must be an integer from {min} to {max}.");
        }

        return value;
    }

    private static int SelectedRelationId(WpfComboBox combo) => combo.SelectedValue is int id ? id : 0;

    private static string NormalizeKatakana(string value)
    {
        var builder = new System.Text.StringBuilder();
        foreach (var ch in (value ?? string.Empty).Trim())
        {
            if (char.IsWhiteSpace(ch)) continue;
            var normalized = ch;
            if (!((normalized >= '\u30A1' && normalized <= '\u30FA') || normalized is '\u30FC' or '\u30FB'))
            {
                throw new InvalidOperationException("Family yomi must contain katakana only.");
            }
            builder.Append(normalized);
        }

        if (builder.Length > San14Constants.ReadingTextChars * 2)
        {
            throw new InvalidOperationException($"Family yomi must be at most {San14Constants.ReadingTextChars * 2} characters.");
        }

        return builder.ToString();
    }
    private static void ApplyReading(OfficerRecord record, string reading)
    {
        var value = (reading ?? string.Empty).Trim();
        record.Reading1 = value.Length > 0 ? value[..Math.Min(San14Constants.ReadingTextChars, value.Length)] : string.Empty;
        value = value.Length > San14Constants.ReadingTextChars ? value[San14Constants.ReadingTextChars..] : string.Empty;
        record.Reading2 = value.Length > 0 ? value[..Math.Min(San14Constants.ReadingTextChars, value.Length)] : string.Empty;
    }

    private void SetGenerateBusy(bool busy, string status)
    {
        GenerateFamilyButton.IsEnabled = !busy;
        GenerateStatusText.Text = status;
        WorkshopStatusText.Text = status;
    }

    private void MarkChanged(string summary)
    {
        HasChanges = true;
        ChangeSummary = summary;
        WorkshopStatusText.Text = summary;
    }

    private void ShowError(Exception ex)
    {
        WorkshopStatusText.Text = ex.Message;
        WpfMessageBox.Show(this, ex.Message, "Family / Deck Lab", MessageBoxButton.OK, MessageBoxImage.Error);
    }
}

internal sealed record OfficerChoice(OfficerRecord Record)
{
    public string Display => $"{Record.DisplayName} / born {Record.BirthYear} / ID {Record.Id} / row {Record.RecordIndex}";
    public override string ToString() => Display;
}

internal sealed record RelationChoice(int Id, string Display);

public sealed record FamilyPolicyChoice(int Id, string Display, string Description, bool IsSpecial);

public sealed class FamilyTraitChoice : System.ComponentModel.INotifyPropertyChanged
{
    private bool _isFixed;
    private bool _isRandom;

    public FamilyTraitChoice(int id, string display, string description)
    {
        Id = id;
        Display = display;
        Description = description;
    }

    public int Id { get; }
    public string Display { get; }
    public string Description { get; }
    public bool IsStrong => FamilyGenerationLookup.IsStrongTrait(Display);

    public bool IsFixed
    {
        get => _isFixed;
        set
        {
            if (_isFixed == value) return;
            _isFixed = value;
            if (value && _isRandom)
            {
                _isRandom = false;
                OnPropertyChanged(nameof(IsRandom));
            }
            OnPropertyChanged(nameof(IsFixed));
        }
    }

    public bool IsRandom
    {
        get => _isRandom;
        set
        {
            if (_isRandom == value) return;
            _isRandom = value;
            if (value && _isFixed)
            {
                _isFixed = false;
                OnPropertyChanged(nameof(IsFixed));
            }
            OnPropertyChanged(nameof(IsRandom));
        }
    }

    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged(string propertyName) =>
        PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(propertyName));
}

internal sealed record GeneratedFamilyItem(OfficerRecord Record, string NameSource)
{
    public string Name => Record.DisplayName;
    public string Yomi => Record.Reading;
    public string Voice => Record.VoiceToneText;
    public int BirthYear => Record.BirthYear;
    public int PolicyLevel => Record.PolicyLevel;
    public int RelationId1 => Record.RelationId1;
    public int SwornSiblingId => Record.SwornSiblingId;
    public int Id => Record.Id;
    public int? FaceSlot => Record.AddFaceSlot;
}













