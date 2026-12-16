namespace EsportsManager.UI
{
    /// <summary>Texts of the bill + chat settlement screen (2026-11-19). The players' lines live in the event text table (talk.*).</summary>
    public static partial class UiStrings
    {
        // ---- chat
        public const string ChatTitle = "队员们说";
        public const string ChatEmpty = "这个赛段大家都很安静。";
        public const string TalkJoin = "，";
        public const string TalkEnd = "。";
        public const string TalkSpecialtyChip = "绝活「{0}」";
        public const string TalkSpecialtyLostChip = "失去绝活「{0}」";
        public const string NameSeparator = "、";

        // ---- bill
        public const string BillTitleFormat = "{0} · 第 {1} 赛段账单";
        public const string BillSubFormat = "第 {0} 年 · No.{1:0000}";
        public const string BillIncome = "收入";
        public const string BillExpense = "支出";
        public const string BillSalary = "薪资";
        public const string BillPeopleFormat = "{0} 人";
        public const string BillMedia = "媒体邀约";
        public const string BillMediaRemarkFormat = "媒体邀约：接受 {0} 个，拒绝 {1} 个";
        public const string BillOther = "其他";
        public const string BillNet = "本赛段净额";
        public const string StampProfit = "盈利";
        public const string StampLoss = "亏损";
    }
}
