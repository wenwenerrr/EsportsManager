using EsportsManager.Teams;

namespace EsportsManager.UI
{
    /// <summary>design/gdd/relationships.md texts: relationship effects, tiers, CP labels and the relationship pop-up.</summary>
    public static partial class UiStrings
    {
        // ---- effects
        public const string EffRelationship = "{0}关系 {1}";
        public const string EffCpSweet = "成为大势 CP";
        public const string EffCpRival = "成为相爱相杀 CP";
        public const string EffCpEnd = "CP 解散";

        // ---- pop-up
        public const string RelationsButton = "关系";
        public const string RelationsTitle = "队内关系";
        public const string RelationsHint = "关系由性格相性决定走向；一起首发、一起赢球会推动它变化，吵架、冷战、团建等事件也会改变它。";
        public const string RelationsNone = "队里暂时没有特别好或特别差的关系。";
        public const string RelationsOthersFormat = "其余 {0} 对关系普通";
        public const string CpSweet = "大势 CP";
        public const string CpRival = "相爱相杀";

        /// <summary>Display name of a relationship tier.</summary>
        public static string TierName(RelationTier t)
        {
            switch (t)
            {
                case RelationTier.Feud: return "死对头";
                case RelationTier.Bad: return "不和";
                case RelationTier.Good: return "合拍";
                case RelationTier.Best: return "挚友";
                default: return "普通";
            }
        }

        /// <summary>Badge text of a CP kind (empty for none).</summary>
        public static string CpName(CpKind k) => k == CpKind.Sweet ? CpSweet : k == CpKind.Rival ? CpRival : "";
    }
}
