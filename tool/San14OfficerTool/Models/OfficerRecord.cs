using System.ComponentModel;
using System.Runtime.CompilerServices;
using San14OfficerTool.Services;

namespace San14OfficerTool.Models;

public sealed class OfficerRecord : INotifyPropertyChanged
{
    private byte[] _bytes;
    private bool _isBatchSelected;

    public OfficerRecord(int recordIndex, byte[] bytes)
    {
        RecordIndex = recordIndex;
        _bytes = bytes.Length == San14Constants.RecordSize
            ? bytes
            : throw new ArgumentException($"Record must be {San14Constants.RecordSize} bytes.", nameof(bytes));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public int RecordIndex { get; }

    public byte[] RawBytes => _bytes;

    public bool IsUsed => Id != 0;

    public bool IsBatchSelected
    {
        get => _isBatchSelected;
        set => SetBatchSelected(value);
    }

    public void SetBatchSelected(bool value, bool notify = true)
    {
        if (_isBatchSelected == value) return;
        _isBatchSelected = value;
        if (notify) OnPropertyChanged(nameof(IsBatchSelected));
    }

    public int Id
    {
        get => BinaryText.ReadUInt16(_bytes, San14Constants.IdOffset);
        set
        {
            BinaryText.WriteUInt16(_bytes, San14Constants.IdOffset, value);
            BinaryText.WriteUInt16(_bytes, San14Constants.ShadowIdOffset, value);
            NotifyAll();
        }
    }

    public int Flag
    {
        get => BinaryText.ReadUInt16(_bytes, San14Constants.FlagOffset);
        set => SetUInt16(San14Constants.FlagOffset, value, nameof(Flag));
    }

    public string FamilyName
    {
        get => BinaryText.ReadFixedUtf16(_bytes, San14Constants.FamilyNameOffset, San14Constants.NameChars);
        set
        {
            BinaryText.WriteFixedUtf16(_bytes, San14Constants.FamilyNameOffset, San14Constants.NameChars, value, reserveTerminator: false);
            NotifyNames();
        }
    }

    public string GivenName
    {
        get => BinaryText.ReadFixedUtf16(_bytes, San14Constants.GivenNameOffset, San14Constants.NameChars);
        set
        {
            BinaryText.WriteFixedUtf16(_bytes, San14Constants.GivenNameOffset, San14Constants.NameChars, value, reserveTerminator: false);
            NotifyNames();
        }
    }

    public string ExtraName
    {
        get => BinaryText.ReadFixedUtf16(_bytes, San14Constants.ExtraNameOffset, San14Constants.NameChars);
        set
        {
            BinaryText.WriteFixedUtf16(_bytes, San14Constants.ExtraNameOffset, San14Constants.NameChars, value, reserveTerminator: false);
            NotifyNames();
        }
    }

    public string DisplayName => $"{FamilyName}{GivenName}";

    public string Reading1
    {
        get => BinaryText.ReadFixedUtf16(_bytes, San14Constants.Reading1Offset, San14Constants.ReadingChars);
        set
        {
            BinaryText.WriteFixedUtf16(_bytes, San14Constants.Reading1Offset, San14Constants.ReadingChars, value, reserveTerminator: true);
            NotifyReadings();
        }
    }

    public string Reading2
    {
        get => BinaryText.ReadFixedUtf16(_bytes, San14Constants.Reading2Offset, San14Constants.ReadingChars);
        set
        {
            BinaryText.WriteFixedUtf16(_bytes, San14Constants.Reading2Offset, San14Constants.ReadingChars, value, reserveTerminator: true);
            NotifyReadings();
        }
    }

    public string Reading3
    {
        get => BinaryText.ReadFixedUtf16(_bytes, San14Constants.Reading3Offset, San14Constants.ReadingChars);
        set
        {
            BinaryText.WriteFixedUtf16(_bytes, San14Constants.Reading3Offset, San14Constants.ReadingChars, value, reserveTerminator: true);
            NotifyReadings();
        }
    }

    public string NameReading => $"{Reading1}{Reading2}";

    public string Reading => $"{NameReading}{Reading3}";

    public bool NormalizeReadingSegments()
    {
        var full = NameReading;
        var segmentLength = San14Constants.ReadingTextChars;
        var reading1 = Slice(full, 0, segmentLength);
        var reading2 = Slice(full, segmentLength, segmentLength);
        if (Reading1 == reading1 && Reading2 == reading2) return false;

        Reading1 = reading1;
        Reading2 = reading2;
        return true;

        static string Slice(string value, int start, int length) => start >= value.Length
            ? string.Empty
            : value.Substring(start, Math.Min(length, value.Length - start));
    }

    public int FaceId
    {
        get => BinaryText.ReadUInt16(_bytes, San14Constants.FaceIdOffset);
        set
        {
            SetUInt16(San14Constants.FaceIdOffset, value, nameof(FaceId), nameof(AddFaceSlot), nameof(OfficialFaceNo));
        }
    }

    public int? AddFaceSlot
    {
        get
        {
            var faceId = FaceId;
            return faceId >= San14Constants.CustomFaceBase ? faceId - San14Constants.CustomFaceBase : null;
        }
        set
        {
            if (value.HasValue)
            {
                FaceId = San14Constants.CustomFaceBase + value.Value;
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(OfficialFaceNo));
        }
    }

    public int? OfficialFaceNo => AddFaceSlot.HasValue ? AddFaceSlot.Value + 1 : null;

    public byte GenderCode
    {
        get => GetByte(San14Constants.GenderOffset);
        set => SetByte(San14Constants.GenderOffset, value, nameof(GenderCode), nameof(GenderText));
    }

    public string GenderText => San14Lookup.GenderName(GenderCode);

    public byte BirthYear
    {
        get => GetByte(San14Constants.BirthYearOffset);
        set => SetByte(San14Constants.BirthYearOffset, value, nameof(BirthYear), nameof(LifeSpan));
    }

    public int DeathYear
    {
        get => BinaryText.ReadUInt16(_bytes, San14Constants.DeathYearOffset);
        set => SetUInt16(San14Constants.DeathYearOffset, value, nameof(DeathYear), nameof(LifeSpan));
    }

    public int LifeSpan => BirthYear == 0 || DeathYear == 0 ? 0 : Math.Max(0, DeathYear - BirthYear + 1);

    public int FatherId
    {
        get => BinaryText.ReadUInt16(_bytes, San14Constants.FatherIdOffset);
        set => SetUInt16(San14Constants.FatherIdOffset, value, nameof(FatherId), nameof(RelationsText));
    }

    public int MotherId
    {
        get => BinaryText.ReadUInt16(_bytes, San14Constants.MotherIdOffset);
        set => SetUInt16(San14Constants.MotherIdOffset, value, nameof(MotherId), nameof(RelationsText));
    }

    public int SpouseId
    {
        get => BinaryText.ReadUInt16(_bytes, San14Constants.SpouseIdOffset);
        set => SetUInt16(San14Constants.SpouseIdOffset, value, nameof(SpouseId), nameof(RelationsText));
    }

    public int SwornSiblingId
    {
        get => BinaryText.ReadUInt16(_bytes, San14Constants.SwornSiblingIdOffset);
        set => SetUInt16(San14Constants.SwornSiblingIdOffset, value, nameof(SwornSiblingId), nameof(RelationsText));
    }

    public int RelationId1
    {
        get => BinaryText.ReadUInt16(_bytes, San14Constants.RelationId1Offset);
        set => SetUInt16(San14Constants.RelationId1Offset, value, nameof(RelationId1), nameof(RelationsText));
    }

    public string RelationsText => string.Join(" ", new[]
    {
        FormatRelation("F", FatherId),
        FormatRelation("M", MotherId),
        FormatRelation("S", SpouseId),
        FormatRelation("B", SwornSiblingId),
        FormatRelation("R1", RelationId1)
    }.Where(x => x.Length > 0));

    public byte Leadership
    {
        get => GetByte(San14Constants.LeadershipOffset);
        set => SetByte(San14Constants.LeadershipOffset, value, nameof(Leadership));
    }

    public byte War
    {
        get => GetByte(San14Constants.WarOffset);
        set => SetByte(San14Constants.WarOffset, value, nameof(War));
    }

    public byte Intelligence
    {
        get => GetByte(San14Constants.IntelligenceOffset);
        set => SetByte(San14Constants.IntelligenceOffset, value, nameof(Intelligence));
    }

    public byte Politics
    {
        get => GetByte(San14Constants.PoliticsOffset);
        set => SetByte(San14Constants.PoliticsOffset, value, nameof(Politics));
    }

    public byte Charm
    {
        get => GetByte(San14Constants.CharmOffset);
        set => SetByte(San14Constants.CharmOffset, value, nameof(Charm));
    }

    public int Trait1
    {
        get => BinaryText.ReadUInt16(_bytes, San14Constants.Trait1Offset);
        set => SetUInt16(San14Constants.Trait1Offset, value, nameof(Trait1), nameof(TraitsText));
    }

    public int Trait2
    {
        get => BinaryText.ReadUInt16(_bytes, San14Constants.Trait2Offset);
        set => SetUInt16(San14Constants.Trait2Offset, value, nameof(Trait2), nameof(TraitsText));
    }

    public int Trait3
    {
        get => BinaryText.ReadUInt16(_bytes, San14Constants.Trait3Offset);
        set => SetUInt16(San14Constants.Trait3Offset, value, nameof(Trait3), nameof(TraitsText));
    }

    public int Trait4
    {
        get => BinaryText.ReadUInt16(_bytes, San14Constants.Trait4Offset);
        set => SetUInt16(San14Constants.Trait4Offset, value, nameof(Trait4), nameof(TraitsText));
    }

    public int Trait5
    {
        get => BinaryText.ReadUInt16(_bytes, San14Constants.Trait5Offset);
        set => SetUInt16(San14Constants.Trait5Offset, value, nameof(Trait5), nameof(TraitsText));
    }

    public string TraitsText => San14Lookup.JoinNames(new[] { Trait1, Trait2, Trait3, Trait4, Trait5 }, San14Lookup.TraitName);

    public int FormationMask
    {
        get => BinaryText.ReadUInt16(_bytes, San14Constants.FormationMaskOffset);
        set => SetUInt16(San14Constants.FormationMaskOffset, value, nameof(FormationMask), nameof(FormationText));
    }

    public string FormationText => San14Lookup.FormationName(FormationMask);

    public byte Tactic1
    {
        get => GetByte(San14Constants.Tactic1Offset + 0);
        set => SetByte(San14Constants.Tactic1Offset + 0, value, nameof(Tactic1), nameof(TacticsText));
    }

    public byte Tactic2
    {
        get => GetByte(San14Constants.Tactic1Offset + 1);
        set => SetByte(San14Constants.Tactic1Offset + 1, value, nameof(Tactic2), nameof(TacticsText));
    }

    public byte Tactic3
    {
        get => GetByte(San14Constants.Tactic1Offset + 2);
        set => SetByte(San14Constants.Tactic1Offset + 2, value, nameof(Tactic3), nameof(TacticsText));
    }

    public byte Tactic4
    {
        get => GetByte(San14Constants.Tactic1Offset + 3);
        set => SetByte(San14Constants.Tactic1Offset + 3, value, nameof(Tactic4), nameof(TacticsText));
    }

    public byte Tactic5
    {
        get => GetByte(San14Constants.Tactic1Offset + 4);
        set => SetByte(San14Constants.Tactic1Offset + 4, value, nameof(Tactic5), nameof(TacticsText));
    }

    public byte Tactic6
    {
        get => GetByte(San14Constants.Tactic1Offset + 5);
        set => SetByte(San14Constants.Tactic1Offset + 5, value, nameof(Tactic6), nameof(TacticsText));
    }

    public byte Tactic7
    {
        get => GetByte(San14Constants.Tactic1Offset + 6);
        set => SetByte(San14Constants.Tactic1Offset + 6, value, nameof(Tactic7), nameof(TacticsText));
    }

    public byte Tactic8
    {
        get => GetByte(San14Constants.Tactic1Offset + 7);
        set => SetByte(San14Constants.Tactic1Offset + 7, value, nameof(Tactic8), nameof(TacticsText));
    }

    public byte Tactic9
    {
        get => GetByte(San14Constants.Tactic1Offset + 8);
        set => SetByte(San14Constants.Tactic1Offset + 8, value, nameof(Tactic9), nameof(TacticsText));
    }

    public byte Tactic10
    {
        get => GetByte(San14Constants.Tactic1Offset + 9);
        set => SetByte(San14Constants.Tactic1Offset + 9, value, nameof(Tactic10), nameof(TacticsText));
    }

    public string TacticsText => San14Lookup.JoinNames(
        new[] { Tactic1, Tactic2, Tactic3, Tactic4, Tactic5, Tactic6, Tactic7, Tactic8, Tactic9, Tactic10 }.Select(x => (int)x),
        San14Lookup.TacticName);

    public byte DoctrineCode
    {
        get => GetByte(San14Constants.DoctrineOffset);
        set => SetByte(San14Constants.DoctrineOffset, value, nameof(DoctrineCode), nameof(DoctrineText));
    }

    public string DoctrineText => San14Lookup.DoctrineName(DoctrineCode);

    public byte PolicyId
    {
        get => GetByte(San14Constants.PolicyOffset);
        set => SetByte(San14Constants.PolicyOffset, value, nameof(PolicyId), nameof(PolicyText));
    }

    public string PolicyText => San14Lookup.PolicyName(PolicyId);

    public byte PolicyLevel
    {
        get => GetByte(San14Constants.PolicyLevelOffset);
        set => SetByte(San14Constants.PolicyLevelOffset, value, nameof(PolicyLevel));
    }

    public byte VoiceTone
    {
        get => GetByte(San14Constants.VoiceToneOffset);
        set => SetByte(San14Constants.VoiceToneOffset, value, nameof(VoiceTone), nameof(VoiceToneText));
    }

    public string VoiceToneText => San14Lookup.VoiceToneName(VoiceTone);

    public string Biography
    {
        get => BinaryText.ReadFixedUtf16(_bytes, San14Constants.BiographyOffset, San14Constants.BiographyChars);
        set
        {
            BinaryText.WriteFixedUtf16(_bytes, San14Constants.BiographyOffset, San14Constants.BiographyChars, value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(RawHex));
        }
    }

    public string RawHex
    {
        get => BinaryText.ToHex(_bytes);
        set
        {
            _bytes = BinaryText.FromHex(value, San14Constants.RecordSize);
            NotifyAll();
        }
    }

    public void AssignDefaultId()
    {
        Id = San14Constants.ExpectedOfficerId(RecordIndex);
        Flag = 4;
    }

    public void ReplaceBytes(byte[] bytes)
    {
        if (bytes.Length != San14Constants.RecordSize)
        {
            throw new ArgumentException($"Record must be {San14Constants.RecordSize} bytes.", nameof(bytes));
        }

        _bytes = bytes;
        NotifyAll();
    }

    public OfficerRecord CloneForIndex(int index)
    {
        var copy = new byte[San14Constants.RecordSize];
        Buffer.BlockCopy(_bytes, 0, copy, 0, copy.Length);
        var clone = new OfficerRecord(index, copy);
        clone.AssignDefaultId();
        return clone;
    }

    public static OfficerRecord CreateBlank(int index, byte[]? template = null)
    {
        var bytes = new byte[San14Constants.RecordSize];
        if (template is { Length: San14Constants.RecordSize })
        {
            Buffer.BlockCopy(template, 0, bytes, 0, bytes.Length);
        }
        else
        {
            BinaryText.WriteUInt16(bytes, San14Constants.FlagOffset, 4);
            for (var i = San14Constants.LeadershipOffset; i <= San14Constants.CharmOffset; i++)
            {
                bytes[i] = 50;
            }
        }

        BinaryText.WriteUInt16(bytes, San14Constants.IdOffset, 0);
        BinaryText.WriteUInt16(bytes, San14Constants.ShadowIdOffset, 0);
        return new OfficerRecord(index, bytes);
    }

    private byte GetByte(int offset) => _bytes[offset];

    private void SetByte(int offset, byte value, string propertyName, params string[] dependentProperties)
    {
        _bytes[offset] = value;
        OnPropertyChanged(propertyName);
        foreach (var property in dependentProperties)
        {
            OnPropertyChanged(property);
        }

        OnPropertyChanged(nameof(RawHex));
    }

    private void SetUInt16(int offset, int value, string propertyName, params string[] dependentProperties)
    {
        if (value < 0 || value > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Value must be 0-65535.");
        }

        BinaryText.WriteUInt16(_bytes, offset, value);
        OnPropertyChanged(propertyName);
        foreach (var property in dependentProperties)
        {
            OnPropertyChanged(property);
        }

        OnPropertyChanged(nameof(RawHex));
    }

    private static string FormatRelation(string label, int value) => value == 0 ? string.Empty : $"{label}:{value}";

    private void NotifyNames()
    {
        OnPropertyChanged(nameof(FamilyName));
        OnPropertyChanged(nameof(GivenName));
        OnPropertyChanged(nameof(ExtraName));
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(RawHex));
    }

    private void NotifyReadings()
    {
        OnPropertyChanged(nameof(Reading1));
        OnPropertyChanged(nameof(Reading2));
        OnPropertyChanged(nameof(Reading3));
        OnPropertyChanged(nameof(NameReading));
        OnPropertyChanged(nameof(Reading));
        OnPropertyChanged(nameof(RawHex));
    }

    private void NotifyAll()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}