using System.Windows;
using San14OfficerTool.Models;
using San14OfficerTool.Services;
using WpfMessageBox = System.Windows.MessageBox;

namespace San14OfficerTool;

public partial class BatchEditDialog : Window
{
    private readonly IReadOnlyList<OfficerRecord> _targets;
    private readonly IReadOnlyList<OfficerRecord> _allRecords;

    public IReadOnlyList<LookupOption> TraitOptions { get; } = San14Lookup.TraitOptions();
    public IReadOnlyList<LookupOption> TacticOptions { get; } = San14Lookup.TacticOptions();
    public IReadOnlyList<LookupOption> DoctrineOptions { get; } = San14Lookup.DoctrineOptions();
    public IReadOnlyList<LookupOption> PolicyOptions { get; } = San14Lookup.PolicyOptions();
    public IReadOnlyList<BatchValueSlot> TraitSlots { get; }
    public IReadOnlyList<BatchValueSlot> TacticSlots { get; }
    public int ChangedCount { get; private set; }

    public BatchEditDialog(IReadOnlyList<OfficerRecord> targets, IReadOnlyList<OfficerRecord> allRecords, OfficerRecord source)
    {
        InitializeComponent();
        _targets = targets;
        _allRecords = allRecords;
        TraitSlots = new[] { source.Trait1, source.Trait2, source.Trait3, source.Trait4, source.Trait5 }
            .Select((value, index) => new BatchValueSlot($"Trait {index + 1}", value)).ToList();
        TacticSlots = new[] { source.Tactic1, source.Tactic2, source.Tactic3, source.Tactic4, source.Tactic5, source.Tactic6, source.Tactic7, source.Tactic8, source.Tactic9, source.Tactic10 }
            .Select((value, index) => new BatchValueSlot($"Tactic {index + 1}", value)).ToList();
        DataContext = this;
        FatherIdBox.Text = source.FatherId.ToString();
        MotherIdBox.Text = source.MotherId.ToString();
        FormationMaskBox.Text = source.FormationMask.ToString();
        FormationText.Text = source.FormationText;
        DoctrineCombo.SelectedValue = (int)source.DoctrineCode;
        PolicyCombo.SelectedValue = (int)source.PolicyId;
        PolicyLevelBox.Text = source.PolicyLevel.ToString();
        BiographyBox.Text = source.Biography;
    }

    private void SelectFormation_Click(object sender, RoutedEventArgs e)
    {
        var current = int.TryParse(FormationMaskBox.Text, out var mask) ? mask : 0;
        var dialog = new FormationSelectDialog(San14Lookup.FormationBitOptions(), current) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        FormationMaskBox.Text = dialog.SelectedMask.ToString();
        FormationText.Text = San14Lookup.FormationName(dialog.SelectedMask);
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!AnySectionSelected()) throw new InvalidOperationException("Select at least one Apply option.");
            var fatherId = ApplyParentsCheck.IsChecked == true ? ParseId(FatherIdBox.Text, "Father ID") : 0;
            var motherId = ApplyParentsCheck.IsChecked == true ? ParseId(MotherIdBox.Text, "Mother ID") : 0;
            var formationMask = ApplyFormationCheck.IsChecked == true ? ParseRange(FormationMaskBox.Text, "Formation", 0, ushort.MaxValue) : 0;
            var policyLevel = ApplyPolicyCheck.IsChecked == true ? ParseRange(PolicyLevelBox.Text, "Policy level", 1, 5) : 1;
            var poolSize = ApplyRandomBondsCheck.IsChecked == true
                ? ParseRange(BondPoolBox.Text, "Candidate pool", 1, Math.Max(1, _allRecords.Count(x => x.IsUsed) - 1))
                : 1;
            var doctrine = ApplyDoctrineCheck.IsChecked == true ? SelectedId(DoctrineCombo, "Doctrine") : 0;
            var policy = ApplyPolicyCheck.IsChecked == true ? SelectedId(PolicyCombo, "Policy") : 0;
            if (ApplyRandomBondsCheck.IsChecked == true && RandomRelationCheck.IsChecked != true && RandomSwornCheck.IsChecked != true)
                throw new InvalidOperationException("Select Relation 1 and/or Sworn sibling for Random Bonds.");

            var answer = WpfMessageBox.Show(this, $"Apply the selected sections to {_targets.Count} officers?", "Batch Edit", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return;

            foreach (var record in _targets)
            {
                if (ApplyTraitsCheck.IsChecked == true) ApplyTraits(record);
                if (ApplyTacticsCheck.IsChecked == true) ApplyTactics(record);
                if (ApplyParentsCheck.IsChecked == true) { record.FatherId = fatherId; record.MotherId = motherId; }
                if (ApplyFormationCheck.IsChecked == true) record.FormationMask = formationMask;
                if (ApplyDoctrineCheck.IsChecked == true) record.DoctrineCode = (byte)doctrine;
                if (ApplyPolicyCheck.IsChecked == true) { record.PolicyId = (byte)policy; record.PolicyLevel = (byte)policyLevel; }
                if (ApplyBiographyCheck.IsChecked == true) record.Biography = BiographyBox.Text;
                if (ApplyRandomBondsCheck.IsChecked == true) ApplyRandomBonds(record, poolSize);
            }
            ChangedCount = _targets.Count;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(this, ex.Message, "Batch Edit", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private bool AnySectionSelected() => ApplyTraitsCheck.IsChecked == true || ApplyTacticsCheck.IsChecked == true ||
        ApplyParentsCheck.IsChecked == true || ApplyRandomBondsCheck.IsChecked == true || ApplyFormationCheck.IsChecked == true ||
        ApplyDoctrineCheck.IsChecked == true || ApplyPolicyCheck.IsChecked == true || ApplyBiographyCheck.IsChecked == true;

    private void ApplyTraits(OfficerRecord r)
    {
        r.Trait1 = TraitSlots[0].Value; r.Trait2 = TraitSlots[1].Value; r.Trait3 = TraitSlots[2].Value;
        r.Trait4 = TraitSlots[3].Value; r.Trait5 = TraitSlots[4].Value;
    }

    private void ApplyTactics(OfficerRecord r)
    {
        var v = TacticSlots.Select(x => checked((byte)x.Value)).ToArray();
        r.Tactic1=v[0]; r.Tactic2=v[1]; r.Tactic3=v[2]; r.Tactic4=v[3]; r.Tactic5=v[4];
        r.Tactic6=v[5]; r.Tactic7=v[6]; r.Tactic8=v[7]; r.Tactic9=v[8]; r.Tactic10=v[9];
    }

    private void ApplyRandomBonds(OfficerRecord record, int poolSize)
    {
        var candidates = _allRecords.Where(x => x.IsUsed && x.Id != record.Id && x.Id != record.FatherId && x.Id != record.MotherId && x.Id != record.SpouseId)
            .OrderBy(_ => Random.Shared.Next()).Take(poolSize).ToList();
        if (candidates.Count == 0) return;
        if (RandomRelationCheck.IsChecked == true) record.RelationId1 = candidates[Random.Shared.Next(candidates.Count)].Id;
        if (RandomSwornCheck.IsChecked == true)
        {
            var sworn = candidates.Where(x => x.Id != record.RelationId1).OrderBy(_ => Random.Shared.Next()).FirstOrDefault() ?? candidates[0];
            record.SwornSiblingId = sworn.Id;
        }
    }

    private static int SelectedId(System.Windows.Controls.ComboBox combo, string label) => combo.SelectedValue is int id ? id : throw new InvalidOperationException($"Select {label}.");
    private static int ParseId(string text, string label) => ParseRange(text, label, 0, ushort.MaxValue);
    private static int ParseRange(string text, string label, int min, int max) => int.TryParse(text, out var value) && value >= min && value <= max ? value : throw new InvalidOperationException($"{label} must be between {min} and {max}.");
}

public sealed class BatchValueSlot
{
    public BatchValueSlot(string label, int value) { Label = label; Value = value; }
    public string Label { get; }
    public int Value { get; set; }
}