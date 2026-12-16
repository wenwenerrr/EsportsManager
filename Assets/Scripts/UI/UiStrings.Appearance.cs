using EsportsManager.Session;

namespace EsportsManager.UI
{
    /// <summary>design/gdd/appearance.md texts: portraits, surgery pop-up, kit pop-up.</summary>
    public static partial class UiStrings
    {
        // ---- surgery
        public const string PortraitTooltip = "点击头像：整容 / 换造型";
        public const string SurgeryTitleFormat = "整容 · {0}";
        public const string SurgeryNow = "现在";
        public const string SurgeryAfter = "整容后（预计）";
        public const string LooksValueFormat = "颜值 {0}";
        public const string LooksChangeFormat = "颜值 {0} → {1}";
        public const string SurgeryParts = "部位";
        public const string SurgeryInborn = "天生";
        public const string SurgicalTag = "手术";
        public const string SurgeryFree = "免费";
        public const string SurgeryRiskFormat = "手术项目各有 {0} 失败风险：失败时该部位会变得更差，费用不退";
        public const string SurgeryTotalFormat = "合计 {0}";
        public const string SurgeryPickHint = "用 ◀ ▶ 选择要调整的部位";
        public const string SurgeryConfirm = "确认整容";
        public const string SurgeryReset = "还原";
        public const string PopupClose = "关闭";
        public const string HarmonyTitle = "搭配";
        public const string HarmonyNone = "没有特别的搭配";
        public const string HarmonyRuleFormat = "{0} + {1} {2}";
        public const string SurgeryDoneFormat = "整容完成！颜值 {0} → {1}，花费 {2}";
        public const string SurgeryFailedFormat = "{0}失败了……颜值 {1} → {2}，花费 {3}";
        public const string PartScoreFormat = "{0} · {1}";

        /// <summary>Refusal text of a surgery check.</summary>
        public static string SurgeryErrorText(SurgeryError e)
        {
            switch (e)
            {
                case SurgeryError.NoChange: return "还没有选择任何改动";
                case SurgeryError.Minor: return "未满 18 岁只能做造型、染发、修眉、美瞳和妆容";
                case SurgeryError.NotEnoughFunds: return "资金不足";
                case SurgeryError.LockedSlot: return "肤色是天生的，不能改";
                case SurgeryError.InTransferWindow: return "转会期内不能整容";
                case SurgeryError.NotOwnPlayer: return "只能给自己队的选手整容";
                default: return "现在不能整容";
            }
        }

        // ---- kit
        public const string KitButton = "队服";
        public const string KitButtonFeeFormat = "改队服（{0}）";
        public const string KitTitle = "队服定制";
        public const string KitCut = "版型";
        public const string KitPattern = "花纹";
        public const string KitPrimary = "主色";
        public const string KitSecondary = "辅色";
        public const string KitFirstFree = "第一次定制免费；之后每次改款需要在转会期进行，收费 {0}";
        public const string KitFeeFormat = "本次改款费用 {0}";
        public const string KitConfirm = "保存队服";
        public const string KitSaved = "队服已更新";

        /// <summary>Refusal text of a kit change.</summary>
        public static string KitErrorText(KitError e)
        {
            switch (e)
            {
                case KitError.NoChange: return "队服没有变化";
                case KitError.OutsideWindow: return "队服已定制过，转会期才能再改";
                case KitError.NotEnoughFunds: return "资金不足";
                default: return "现在不能改队服";
            }
        }
    }
}
