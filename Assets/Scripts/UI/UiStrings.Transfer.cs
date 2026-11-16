using EsportsManager.Leagues;

namespace EsportsManager.UI
{
    /// <summary>Story 005 / transfer.md rev 4 texts: transfer window and hub, salary breakdown, media, crisis, transfer news.</summary>
    public static partial class UiStrings
    {
        // ---- window frame
        public const string XferTitleFormat = "转会期 · 第 {0} 年结束";
        public const string XferRunwayFormat = "资金 {0} · 还能撑 {1} 个赛段";
        public const string XferRunwayInfinite = "资金 {0} · 无工资支出";
        public const string XferContinue = "下一步";
        public const string XferUnanswered = "还有选手没有处理";
        public const string XferWatching = "其他俱乐部正在操作……";
        public static readonly string[] XferSteps = { "退役", "更替", "续约", "挖角", "转会桌", "拍卖", "完成" };
        public const string XferRolloverFormat = "年度更替：{0} 人退役，{1} 名新人进入自由选手池；联赛工资指数 {2} → {3}";
        public const string XferNothing = "本步没有需要你处理的事项";

        // ---- salary breakdown
        public const string BreakdownFormat = "基础 {0} + 行情 {1} + 荣誉 {2} + 绝活 {3} + 年限 {4} = {5}";

        // ---- retirement requests (talent.md rev 4)
        public const string RetireTitle = "退役：这些老将想退役";
        public const string RetireHint = "同意：转会期开始时退役。挽留：继续效力，年龄衰退照常、压力更容易升高、心情下降。卖掉：在本转会期挂牌拍卖（身价含年龄折扣）";
        public const string RetireLineFormat = "评分 {0} · 身价 {1} · 合同剩 {2} 年";
        public const string RetireForced = "到龄退役（33 岁）";
        public const string RetireAgree = "同意";
        public const string RetireRetain = "挽留";
        public const string RetireSell = "卖掉";
        public const string RetireAgreed = "将退役";
        public const string RetireRetained = "已挽留";
        public const string RetireSold = "将挂牌出售";

        // ---- renewal
        public const string RenewTitle = "续约：合同到期的选手";
        public const string RenewHint = "年轻选手长约更贵，老将长约打折；放走的选手进入自由选手池";
        public const string RenewYearsFormat = "{0} 年 {1}";
        public const string ReleaseBtn = "放走";
        public const string RenewedFormat = "已续约 {0} 年，年薪 {1}";
        public const string Released = "已放走";
        public const string RenewOldFormat = "原年薪 {0}";

        // ---- poaching
        public const string PoachLineFormat = "{0} · 评分 {1} · 荣誉 {2} · 转会费 {3} · 来我队年薪 {4}";
        public const string PoachQueue = "报价";
        public const string PoachNone = "现在没有你付得起的挖角对象（或名单已满 8 人）";
        public const string PoachPopupTitle = "收到挖角报价";
        public const string PoachPopupBodyFormat = "{0} 想要 {1}（{2}）";
        public const string PoachFeeFormat = "转会费：{0}";
        public const string PoachRetainFormat = "加薪留人：年薪 {0} → {1}，合同 +1 年（每个合同期只能留一次）";
        public const string PoachValueFormat = "当前身价 {0} · 薪资满意度 {1}";
        public const string PoachAccept = "接受转会费";
        public const string PoachRetain = "加薪留人";
        public const string PoachRetainUsed = "本合同期已经加薪留过一次，只能接受";
        public const string SatisfactionLow = "被低估";
        public const string SatisfactionOk = "合理";
        public const string SatisfactionHigh = "偏高";

        // ---- hub (转会桌)
        public const string ChoiceScout = "选拔";
        public const string ChoiceScoutHintFormat = "费用 {0}，生成 1 名 16–19 岁新人直接签入（3 年）；评分要到新赛季才揭晓，年薪基本固定；每个位置每个转会期一次；未满 18 岁不能上场、年薪减半；入队时可改一次名";
        public const string HubRosterFormat = "我的阵容 {0} / {1} 人（挂牌中的算作已离队）";
        public const string HubLaneEmpty = "空缺";
        public const string HubMinorTag = " · 未成年";
        public const string HubListedTag = " · 挂牌中";
        public const string HubNewTag = " · 新签";
        public const string HubPlayerFormat = "评分 {0} · 身价 {1} · 年薪 {2}";
        public const string HubPlayerHiddenFormat = "评分 ？ · 身价 ？ · 年薪 {0}（新赛季揭晓）";
        public const string HubList = "挂牌拍卖";
        public const string HubSetReserve = "设底价";
        public const string HubUnlist = "撤回";
        public const string HubFreeMarket = "自由市场卖";
        public const string HubToLeague = "6 折卖联盟";
        public const string Rename = "改名";
        public const string RenameRefused = "改名失败：新人只能在入队时改一次名，名字不能为空、超过 12 个字或与其他选手重名";
        public const string RenamedFormat = "已改名为 {0}";
        public const string HubBlockedFormat = "还不能完成转会：名单 {0} 人（需要 5–8 人）；缺满 18 岁主分路选手的位置：{1}";
        public const string HubFinish = "完成转会";
        public const string HubTabPoach = "挖人";
        public const string HubTabFree = "自由市场";
        public const string HubTabScout = "全国选拔";
        public const string HubTabAuction = "拍卖";
        public const string HubPoachHint = "向 AI 首发报价，对方当场决定接受或加薪留人；每名选手每年只能被报价一次";
        public const string HubFreeHint = "签下自由选手（2 年合同）；卖人：在左侧点「自由市场卖」，有 AI 想要就按身价立即成交";
        public const string HubScoutedFormat = "已选拔 {0}（{1} 岁 · 潜力 {2}）";
        public const string HubAuctionHint = "拍卖会每个转会期只能进入一次：先在左侧挂牌要卖的人并设底价，再进入。流拍的人转到自由市场按身价卖，还没人要就 6 折卖给联盟。不进入的话，完成转会时自动开拍（你不参与竞价）";
        public const string HubAuctionDone = "本转会期的拍卖会已经结束";
        public const string HubEnterAuction = "进入拍卖会";
        public const string HubNoBuyerFormat = "自由市场上没有俱乐部想要 {0}：可以留下，或 6 折卖给联盟";
        public const string HubSoldFormat = "{0} 在自由市场卖给 {1}，收入 ¥{2}";
        public const string HubPoachDoneFormat = "挖角成功：{0} 从 {1} 加盟（转会费 ¥{2}）";
        public const string HubPoachRetainedFormat = "{1} 加薪留住了 {0}（没有花转会费，¥{2}）";
        public const string ScoutNeedHigh = "这个位置比较缺人";
        public const string ScoutNeedLow = "不缺人";
        public const string LotLineFormat = "{0} · {1} · {2} 岁 · 潜力 {3} · 身价 {4} · 起拍 {5}";
        public const string LotKindYouth = "新人";
        public const string LotKindFree = "自由";
        public const string LotKindListedFormat = "{0} 挂牌";
        public const string LotKindForcedFormat = "{0} 强制挂牌";

        // ---- auction
        public const string AuctionTitle = "拍卖会";
        public const string AuctionPriceFormat = "当前价 {0} · 下一口 {1}";
        public const string AuctionTopFormat = "最高出价：{0}";
        public const string AuctionNobody = "还没有人出价";
        public const string AuctionInFormat = "在场：{0}";
        public const string AuctionRaiseFormat = "加价到 {0}";
        public const string AuctionExit = "退出";
        public const string AuctionAuto = "自动跟价到上限";
        public const string AuctionAutoLabel = "上限（元）";
        public const string AuctionSoldFormat = "成交 {0} → {1}";
        public const string AuctionUnsold = "流拍";
        public const string AuctionPending = "待拍";
        public const string AuctionLive = "竞拍中";
        public const string AuctionCantBid = "资金不足或名单已满 8 人，只能退出";
        public const string LeagueName = "联赛";

        // ---- free agents
        public const string ResignNoMissing = "无";
        public const string ResignSign = "签下";
        public const string ResignLineFormat = "{0} · {1} · {2} 岁 · 评分 {3} · 潜力 {4} · 年薪 {5}";
        public const string ResignMissingTag = "补空缺";

        // ---- errors
        public static string XferError(TransferError e)
        {
            switch (e)
            {
                case TransferError.Funds: return "资金不足";
                case TransferError.RosterFull: return "名单已满 8 人";
                case TransferError.RosterGuard: return "名单不能少于 5 人，也不能失去分路唯一的主分路首发";
                case TransferError.IncompleteRoster: return "名单需要 5–8 人，五个位置都要有满 18 岁的主分路选手";
                case TransferError.NotAllowed: return "这名选手现在不能这样处理（本年新签 / 已报价 / 已挂牌 / 已选拔过这个位置 / 锁定）";
                case TransferError.AuctionDone: return "本转会期的拍卖会已经开过了";
                case TransferError.NoBuyer: return "自由市场上没有俱乐部想要他";
                case TransferError.Unanswered: return XferUnanswered;
                case TransferError.BadYears: return "合同年限只能是 1–3 年";
                default: return "现在不能这样操作";
            }
        }

        public const string ListSeparator = "、";
        public const string EmptyLane = "—";
        public const string XferStepFormat = "{0} {1}";
        public const string PotentialShortFormat = "潜力 {0}";

        // ---- media invitations (economy.md 媒体邀约, 2026-10-30)
        public const string MediaTitle = "媒体邀约";
        public const string MediaCountFormat = "本赛段 {0} 份";
        public const string MediaLineFormat = "邀约 {0}：收入 ¥{1} · 俱乐部人气 +{2} · 每名首发压力 +{3}";
        public const string MediaCostFormat = "接受消耗 1 个俱乐部行动点（不占队员次数，剩余 {0} 点）· 拒绝或不回应：俱乐部人气 -{1}";
        public const string MediaAccepted = "已接受";
        public const string MediaDeclined = "已拒绝";
        public const string MediaBadgeFormat = "媒体邀约 {0}";
        public const string MediaAcceptedMsg = "已接受媒体邀约";
        public const string MediaDeclinedMsg = "已拒绝媒体邀约";
        public const string Close = "关闭";

        // ---- notices: fire sale, crisis, chip-ins (economy.md 财务危机与解雇)
        public const string NoticeTitle = "财务通知";
        public const string NoticeFireSaleFormat = "资金为负，俱乐部自救：{0} 被卖给联盟，收入 ¥{1}";
        public const string NoticeCrisisStartFormat = "自救后资金仍为负（赤字 ¥{0}）：俱乐部进入财务危机，{1} 个赛段内资金回正，否则你将被解雇";
        public const string NoticeChipInFormat = "{0} 拿出自己的 ¥{1} 帮俱乐部渡过难关";
        public const string NoticeCrisisOver = "资金回正，财务危机解除";
        public const string NoticeOk = "知道了";
        public const string CrisisTitle = "财务危机";
        public const string CrisisFormat = "还剩 {0} 个赛段 · 赤字 ¥{1} · 默契高、心情好的队员可能自掏腰包；到期仍为负将被解雇";

        // ---- dismissal (被解雇)
        public const string FiredTitle = "被解雇";
        public const string FiredFormat = "{0} 财务危机未能化解（赤字 ¥{1}），董事会解雇了你。俱乐部转由 AI 托管，赤字转为联盟贷款。三家俱乐部向你抛出橄榄枝：";
        public const string FiredTakenFormat = "你接手了 {0}，本赛季继续";

        // ---- auction results page
        public const string StepNoDecision = "（拍卖会上没有你的交易）";
        public const string StepBoughtFormat = "买入 {0}：¥{1}";
        public const string StepSoldFormat = "卖出 {0} 给 {1}：¥{2}";
        public const string StepUnsoldSaleFormat = "{0} 流拍，自由市场也没人要，以 ¥{1} 卖给联盟";
        public const string StepFreeMarketFormat = "{0} 流拍，转到自由市场卖给 {1}：¥{2}";
        public const string StepUnsoldKeptFormat = "{0} 流拍，因阵容人数或位置保护留队";
        public const string StepAuctionDone = "拍卖已结束";
        public const string StepAuctionNext = "查看拍卖结果并继续";

        // ---- news
        public const string NewsPoachFormat = "{0} 从 {1} 挖走 {2}（转会费 ¥{3}）";
        public const string NewsAuctionLeagueFormat = "{0} 在拍卖会买下 {1}（¥{2}）";
        public const string NewsAuctionListedFormat = "{0} 从 {1} 买下挂牌选手 {2}（¥{3}）";
        public const string NewsForcedListingFormat = "{0} 被迫挂牌 {1}";
        public const string NewsRetainFormat = "{0} 加薪留住 {1}（拒绝了 {2} 的报价）";
        public const string NewsFreeMarketFormat = "{0} 在自由市场从 {1} 买下 {2}（¥{3}）";
        public const string NewsRetirementFormat = "{0} 的 {1} 退役";
    }
}
