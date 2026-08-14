using System.Windows.Media.Imaging;

namespace San14OfficerTool.Services;

internal sealed class FaceStore
{
    public string? FaceRoot { get; private set; }

    public IReadOnlyList<string> Names { get; private set; } = Array.Empty<string>();

    public HashSet<int> OccupiedSlots { get; } = new();

    public void Load(string faceRoot)
    {
        FaceRoot = faceRoot;
        OccupiedSlots.Clear();

        var managePath = Path.Combine(faceRoot, "ManageData.s14");
        if (File.Exists(managePath))
        {
            var manage = File.ReadAllBytes(managePath);
            for (var i = 0; i < manage.Length / 3; i++)
            {
                if (manage[i * 3] != 0 || manage[i * 3 + 1] != 0 || manage[i * 3 + 2] != 0)
                {
                    OccupiedSlots.Add(i);
                }
            }
        }

        var namePath = Path.Combine(faceRoot, "NameSetting.txt");
        Names = File.Exists(namePath)
            ? File.ReadAllLines(namePath)
            : Array.Empty<string>();
    }

    public string GetName(int? slot)
    {
        if (slot is null)
        {
            return string.Empty;
        }

        return slot.Value >= 0 && slot.Value < Names.Count ? Names[slot.Value] : string.Empty;
    }

    public string? GetPreviewPath(int? slot)
    {
        if (slot is null || FaceRoot is null)
        {
            return null;
        }

        return Path.Combine(FaceRoot, "EDIT_KAO_S", $"EDIT_KAO_S_{slot.Value}.s14.zp");
    }

    public bool HasPreview(int? slot)
    {
        var path = GetPreviewPath(slot);
        return path is not null && File.Exists(path);
    }

    public BitmapSource? LoadPreview(int? slot)
    {
        var path = GetPreviewPath(slot);
        if (path is null || !File.Exists(path))
        {
            return null;
        }

        var raw = ZpDecoder.Decompress(File.ReadAllBytes(path));
        return DxtDecoder.DecodeG1TPreview(raw);
    }

    public BitmapSource? LoadListPreview(int? slot)
    {
        var source = LoadPreview(slot);
        if (source is null) return null;

        // EDIT_KAO_S is a 512px atlas: the list portrait occupies the left 75%;
        // the narrow right section contains a separate game-use region.
        var portraitWidth = Math.Max(1, source.PixelWidth * 3 / 4);
        var portrait = new CroppedBitmap(source, new System.Windows.Int32Rect(0, 0, portraitWidth, source.PixelHeight));
        portrait.Freeze();
        return portrait;
    }

    public static string? FindDefaultFaceRoot()
    {
        var candidates = new List<string>();
        AddCandidate(candidates, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "KoeiTecmo", "SAN14", "ADD_FACE"));
        AddCandidate(candidates, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "KoeiTecmo", "San14", "ADD_FACE"));

        AddOneDriveCandidates(candidates, Environment.GetEnvironmentVariable("OneDrive"));
        AddOneDriveCandidates(candidates, Environment.GetEnvironmentVariable("OneDriveConsumer"));
        AddOneDriveCandidates(candidates, Environment.GetEnvironmentVariable("OneDriveCommercial"));

        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(userProfile))
        {
            AddOneDriveCandidates(candidates, Path.Combine(userProfile, "OneDrive"));
            var oneDriveRoot = Path.Combine(userProfile, "OneDrive");
            if (Directory.Exists(oneDriveRoot))
            {
                foreach (var child in Directory.EnumerateDirectories(oneDriveRoot))
                {
                    AddOneDriveCandidates(candidates, child);
                }
            }
        }

        return candidates.FirstOrDefault(Directory.Exists);
    }

    private static void AddOneDriveCandidates(List<string> candidates, string? root)
    {
        if (string.IsNullOrWhiteSpace(root))
        {
            return;
        }

        AddCandidate(candidates, Path.Combine(root, "KoeiTecmo", "SAN14", "ADD_FACE"));
        AddCandidate(candidates, Path.Combine(root, "KoeiTecmo", "San14", "ADD_FACE"));
    }

    private static void AddCandidate(List<string> candidates, string path)
    {
        if (!candidates.Contains(path, StringComparer.OrdinalIgnoreCase))
        {
            candidates.Add(path);
        }
    }
}
