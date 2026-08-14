namespace San14OfficerTool.Services;

internal static class FamilyGenerationLookup
{
    private static readonly IReadOnlyDictionary<int, string> PolicyDescriptions = new Dictionary<int, string>
    {
        [1] = "戦闘：魚鱗陣形の効果が上昇",
        [2] = "戦闘：鋒矢陣形の効果が上昇",
        [3] = "戦闘：雁行陣形の効果が上昇",
        [4] = "戦闘：方円陣形の効果が上昇",
        [5] = "戦闘：鶴翼陣形の効果が上昇",
        [6] = "戦闘：長蛇陣形の効果が上昇",
        [7] = "戦闘：錐行陣形の効果が上昇",
        [8] = "戦闘：井闌・衝車・投石陣形の効果が上昇",
        [10] = "支援：部隊・都市の士気上限が上昇",
        [11] = "支援：部隊の兵糧消費量が減少",
        [12] = "支援：輸送隊の機動と輸送量が上昇",
        [13] = "支援：レベルで施設を解放（石壁、軍楽台、砦、投石台）",
        [14] = "支援：都市の耐久回復量と建設速度が上昇",
        [19] = "謀略：火計の効果が上昇。レベルで火船・猛火罠を解放",
        [20] = "謀略：レベルで鉄索・落石・射台などの施設を解放",
        [21] = "謀略：都市の反撃、建物からの攻撃によるダメージが増加",
        [22] = "謀略：部隊が移動した敵勢力地域の開発を減少させる",
        [23] = "謀略：外交交渉時に要求される金・兵糧の量が減少",
        [28] = "内政：募兵担当官による兵士上昇量が増加",
        [29] = "内政：地域担当官による開発上昇量が増加",
        [30] = "内政：地域担当官による治安上昇量が増加",
        [31] = "内政：訓練担当官による士気上昇量が増加",
        [32] = "内政：都市の耐久上限が上昇",
        [37] = "人事：命令書が増加",
        [38] = "人事：地域・訓練・募兵担当官の費用が減少",
        [39] = "人事：レベルで蒙衝・楼船を解放",
        [40] = "人事：配下武将の経験獲得量が上昇",
        [41] = "人事：武将の傷病の回復確率が上昇",
        [46] = "戦闘：戦闘の全政策の効果を発揮",
        [47] = "支援：支援の全政策の効果を発揮",
        [48] = "謀略：謀略の全政策の効果を発揮",
        [49] = "内政：内政の全政策の効果を発揮",
        [50] = "人事：人事の全政策の効果を発揮"
    };

    private static readonly IReadOnlyDictionary<string, string> TraitDescriptions = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["接待"] = "常時：交易友好増加20、交易移動日数短縮10",
        ["破竹"] = "常時：捕縛確率増加30、状態異常無効",
        ["搬送"] = "常時：輸送機動増加6、輸送量増加20",
        ["軍神"] = "味方影響範囲で部隊に全能力増減4、ターン開始時に負傷兵回復10",
        ["忍耐"] = "常時：状態異常無効、士気減少増減30",
        ["無双"] = "味方影響範囲で部隊に攻軍増減4、ターン開始時に負傷兵回復10",
        ["畏怖"] = "敵影響範囲で部隊に全能力増減-1、士気減少増減-1",
        ["鬼発"] = "常時：建設速度増加30、石兵八陣解放",
        ["共鳴"] = "常時：連携参加率優遇、占領範囲必要兵士数減少30"
    };

    public static string PolicyDescription(int id) =>
        PolicyDescriptions.TryGetValue(id, out var description) ? description : "効果説明は未登録です。";

    public static string TraitDescription(string display)
    {
        var name = display.Split(" (", StringSplitOptions.None)[0].Trim();
        return TraitDescriptions.TryGetValue(name, out var description) ? description : "";
    }

    public static bool IsSpecialPolicy(int id) => id is >= 46 and <= 50;

    public static bool IsStrongTrait(string display)
    {
        var name = display.Split(" (", StringSplitOptions.None)[0].Trim();
        return name is "妖雄" or "梟雄" or "洞察" or "神眼" or "虚実" or "火神"
            or "飛将" or "脱兎" or "任才" or "神威" or "黄天" or "闘将"
            or "覇業" or "神将" or "伏龍" or "鳳雛" or "神機";
    }
}

