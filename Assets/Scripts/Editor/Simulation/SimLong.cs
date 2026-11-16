using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using EsportsManager.Leagues;
using static EsportsManager.EditorTools.Simulation.SimMath;
using Debug = UnityEngine.Debug;

namespace EsportsManager.EditorTools.Simulation
{
    /// <summary>
    /// The long-horizon balance report (economy.md EV6-EV8, transfer.md XV5, league.md LV3; 2026-11-03 decisions): every bot x offer
    /// and the all-AI league over 12 played years on the real game code. Reports observations against the GDD targets and never
    /// changes a config. Batch: -simLong 1 -simYears 12 -simLeagueYears 12 -simBots ... -simRaw dir (TSV tables for further analysis).
    /// </summary>
    public static class SimLong
    {
        /// <summary>Bots of the long report: reference plan, autopilot, strongest plan, counter plan, contracts, scouting, trading, money, no plan.</summary>
        public static readonly string[] DefaultBots = { "balanced", "ai", "greedy", "counter", "contract", "scout", "seller", "business", "idle" };

        private static string F(string fmt, params object[] a) => string.Format(CultureInfo.InvariantCulture, fmt, a);
        private const int Censored = 99;

        private sealed class Row
        {
            public long Seed; public OfferTier Offer; public string Bot; public BotRun Run;
            public int FirstNeg, Titles, FirstTitle;
        }

        /// <summary>Runs the batch and writes sim-long-&lt;date&gt;.md; returns its path.</summary>
        public static string Run(SimEntry.Settings s)
        {
            var texts = SimTexts.Load();
            var seeds = Enumerable.Range(0, s.Seeds).Select(i => (long)(s.SeedStart + i)).ToList();
            var bots = s.Bots.Count == SimBot.All.Length ? DefaultBots.ToList() : s.Bots;
            var variant = s.Variants != null && s.Variants.Count > 0 ? s.Variants[0] : SimVariant.Shipped;
            var opt = new SimOptions { Bots = bots, PlayYears = s.Years, LeagueYears = s.LeagueYears, Samples = false, Workers = s.Workers };
            var sw = Stopwatch.StartNew();
            Debug.Log("[sim-long] " + variant + ": " + seeds.Count + " seeds x " + s.Years + " years, bots " + string.Join(",", bots));
            var res = SimRunner.RunBatch(texts, variant, seeds, opt);
            double sec = sw.Elapsed.TotalSeconds;
            var check = SimRunner.RunBatch(texts, variant, seeds.Take(1).ToList(), new SimOptions { Bots = bots.Take(2).ToList(), PlayYears = s.Years, LeagueYears = 1, Samples = false, Workers = 1 });
            bool same = check[0].Runs.All(kv => res[0].Runs[kv.Key].Hash == kv.Value.Hash);
            string md = Write(res, bots, s, variant, sec, same);
            Directory.CreateDirectory(s.Out);
            string tag = s.ExpTag.Length > 0 ? "-" + s.ExpTag : "";
            string path = Path.Combine(s.Out, "sim-long-" + s.Date + tag + ".md");
            File.WriteAllText(path, md, new UTF8Encoding(false));
            if (s.Raw != null) WriteRaw(res, s.Raw, tag);
            Debug.Log("[sim-long] report: " + path + " (" + sec.ToString("F0", CultureInfo.InvariantCulture) + " s)");
            return path;
        }

        private static Row ToRow(long seed, OfferTier o, string bot, BotRun run)
        {
            var r = new Row { Seed = seed, Offer = o, Bot = bot, Run = run, FirstNeg = Censored, FirstTitle = Censored };
            foreach (var y in run.Years)
            {
                if (r.FirstNeg == Censored && (y.Trace.Min() < 0 || y.Fire > 0 || y.CrisisSegs > 0)) r.FirstNeg = y.Year;
                if (y.Champ == y.ClubId) { r.Titles++; if (r.FirstTitle == Censored) r.FirstTitle = y.Year; }
            }
            return r;
        }

        private static string Num(double v) => double.IsNaN(v) ? "-" : v.ToString("0.##", CultureInfo.InvariantCulture);
        private static string Wan(double v) => double.IsNaN(v) ? "-" : (v / 10000.0).ToString("0.0", CultureInfo.InvariantCulture);
        private static string MedFirstNeg(IEnumerable<Row> rows)
        {
            var l = rows.Select(r => (double)r.FirstNeg).ToList();
            if (l.Count == 0) return "-";
            double m = Median(l);
            return m > 12 ? "> 12" : Num(m);
        }

        private static IEnumerable<PlayerYear> BeforeFiring(Row r) => r.Run.Years.TakeWhile(y => r.Run.FiredYear == 0 || y.Year < r.Run.FiredYear);

        private static string Write(List<SeedResult> res, List<string> bots, SimEntry.Settings s, SimVariant v, double sec, bool same)
        {
            var rows = new List<Row>();
            foreach (var r in res) foreach (var kv in r.Runs) rows.Add(ToRow(r.Seed, kv.Key.Item1, kv.Key.Item2, kv.Value));
            var offers = new[] { OfferTier.Strong, OfferTier.Mid, OfferTier.Weak };
            int Y = s.Years;
            var sb = new StringBuilder();
            void L(string t = "") => sb.AppendLine(t);
            L("# 长期平衡模拟（" + s.Date + "，配置 " + v + "）");
            L();
            L(F("> {0} 个种子（从 {1} 起）× {2} 个机器人 × 3 份聘书 × {3} 年，另有全 AI 联赛 {4} 年。耗时 {5:F0} 秒。同种子单线程重跑哈希{6}。全部跑真实游戏代码，只记录，不改配置。", res.Count, s.SeedStart, bots.Count, Y, s.LeagueYears, sec, same ? "相同" : "**不同**"));
            L();

            // ---- health
            L("## 0. 运行健康");
            L();
            L("| 机器人 | 拒绝的计划 | 转会期回退 | 被解雇（次/局） | 12 年内被解雇的局 % | 危机开始（次/局） | 自救卖人（人/局） |");
            L("|---|---|---|---|---|---|---|");
            foreach (var b in bots)
            {
                var g = rows.Where(r => r.Bot == b).ToList();
                L(F("| {0} | {1} | {2} | {3:F2} | {4:F0}% | {5:F2} | {6:F2} |", b, g.Sum(r => r.Run.InvalidPlans), g.Sum(r => r.Run.WindowFallbacks), g.Average(r => r.Run.Firings.Count), Pct(g.Select(r => r.Run.Firings.Count > 0)), g.Average(r => r.Run.CrisisStarts), g.Average(r => r.Run.FireSales)));
            }
            var note = rows.Select(r => r.Run.Note).FirstOrDefault(n => !string.IsNullOrEmpty(n) && n != " | ");
            if (note != null) L("\n首个异常：`" + note.Replace("|", "/") + "`");
            L();

            // ---- EV6
            L("## 1. EV6 长期下滑（目标：中等运营、没拿过年度冠军，首次资金 < 0 的年份中位数在 8～10 年；第 3 年起 3 年滑动平均变化为负）");
            L();
            L("首次资金 < 0 = 赛段末资金为负、自救卖人或进入危机。\"> 12\" 表示过半数 12 年内都没发生。");
            L();
            L("| 机器人 | 聘书 | 没夺冠的局 | 首次 < 0 中位年 | P25 | P75 | 12 年没发生 % | 落在 8～10 年 % |");
            L("|---|---|---|---|---|---|---|---|");
            foreach (var b in bots)
                foreach (var o in offers)
                {
                    var g = rows.Where(r => r.Bot == b && r.Offer == o && r.Titles == 0).ToList();
                    if (g.Count == 0) { L(F("| {0} | {1} | 0 | - | - | - | - | - |", b, o)); continue; }
                    var fn = g.Select(r => (double)r.FirstNeg).ToList();
                    string QS(double p) { double q = Q(fn, p); return q > Y ? "> 12" : Num(q); }
                    L(F("| {0} | {1} | {2} | {3} | {4} | {5} | {6:F0}% | {7:F0}% |", b, o, g.Count, MedFirstNeg(g), QS(.25), QS(.75), Pct(g.Select(r => r.FirstNeg == Censored)), Pct(g.Select(r => r.FirstNeg >= 8 && r.FirstNeg <= 10))));
                }
            L();
            L("### 资金中位数（万元，每年末；被解雇后不计，n = 还在第一家俱乐部的局）");
            L();
            L("| 机器人 | 聘书 | " + string.Join(" | ", Enumerable.Range(1, Y).Select(y => "Y" + y)) + " | Y12 n |");
            L("|---|---|" + string.Concat(Enumerable.Repeat("---|", Y)) + "---|");
            foreach (var b in bots)
                foreach (var o in offers)
                {
                    var g = rows.Where(r => r.Bot == b && r.Offer == o && r.Titles == 0).ToList();
                    var cells = Enumerable.Range(1, Y).Select(y => Wan(Median(g.SelectMany(r => BeforeFiring(r).Where(py => py.Year == y).Select(py => (double)py.Funds)))));
                    L(F("| {0} | {1} | {2} | {3} |", b, o, string.Join(" | ", cells), g.Count(r => r.Run.FiredYear == 0)));
                }
            L();
            L("### 3 年滑动平均的年资金变化（万元/年，没夺冠，同上口径；目标第 3 年起为负）");
            L();
            L("| 机器人 | 聘书 | " + string.Join(" | ", Enumerable.Range(3, Math.Max(0, Y - 2)).Select(y => "Y" + y)) + " |");
            L("|---|---|" + string.Concat(Enumerable.Repeat("---|", Math.Max(0, Y - 2))));
            foreach (var b in bots.Where(b => b == "balanced" || b == "ai" || b == "contract" || b == "counter"))
                foreach (var o in offers)
                {
                    var g = rows.Where(r => r.Bot == b && r.Offer == o && r.Titles == 0).ToList();
                    var cells = Enumerable.Range(3, Math.Max(0, Y - 2)).Select(y => Wan(Mean(g.SelectMany(r =>
                    {
                        var ys = BeforeFiring(r).ToDictionary(py => py.Year);
                        return ys.ContainsKey(y) && ys.ContainsKey(y - 3 > 0 ? y - 3 : 1) ? new[] { (ys[y].Funds - ys[y - 3 > 0 ? y - 3 : 1].Funds) / (double)Math.Max(1, y - Math.Max(1, y - 3)) } : new double[0];
                    }))));
                    L(F("| {0} | {1} | {2} |", b, o, string.Join(" | ", cells)));
                }
            L();

            // ---- EV7
            L("## 2. EV7 夺冠回报（目标：冠军年净收支 ≥ 当年工资 30%（中位）；夺过冠的首次 < 0 比没夺过的晚 2～3 年）");
            L();
            L("| 机器人 | 夺冠的局 % | 总夺冠年 | 冠军年 净收支/工资 中位 | 非冠军年 净收支/工资 中位 | 冠军年 奖金 万 | 冠军年 工资 万 | 冠军年 奖金/收入 % | 全部年 奖金/收入 % | 夺过冠 首次<0 | 没夺过 首次<0 | 首冠前未<0 的夺冠局 首次<0 |");
            L("|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var b in bots)
            {
                var g = rows.Where(r => r.Bot == b).ToList();
                var all = g.SelectMany(r => r.Run.Years.Where(y => y.Wages > 0)).ToList();
                var cy = all.Where(y => y.Champ == y.ClubId).ToList();
                var ny = all.Where(y => y.Champ != y.ClubId).ToList();
                L(F("| {0} | {1:F0}% | {2} | {3} | {4} | {5} | {6} | {7:F0}% | {8:F0}% | {9} | {10} | {11} |", b, Pct(g.Select(r => r.Titles > 0)), cy.Count,
                    Num(Median(cy.Select(y => (y.Funds - y.FundsStart) / (double)y.Wages))), Num(Median(ny.Select(y => (y.Funds - y.FundsStart) / (double)y.Wages))),
                    Wan(Median(cy.Select(y => (double)y.Prize))), Wan(Median(cy.Select(y => (double)y.Wages))),
                    100 * Median(cy.Where(y => y.Income > 0).Select(y => y.Prize / (double)y.Income)), 100 * Mean(all.Where(y => y.Income > 0).Select(y => y.Prize / (double)y.Income)),
                    MedFirstNeg(g.Where(r => r.Titles > 0)), MedFirstNeg(g.Where(r => r.Titles == 0)), MedFirstNeg(g.Where(r => r.Titles > 0 && r.FirstTitle < r.FirstNeg))));
            }
            L();

            // ---- EV8 / XV5
            var aiSales = res.SelectMany(r => r.AllAi.SelectMany(y => y.Window.Sales)).ToList();
            L("## 3. EV8 / XV5 卖人（目标：拍卖 + 自由市场 成交价/身价 中位 ≥ 0.9；挂牌拍卖成交率 ≥ 60%；卖给联盟 ≤ 25%）");
            L();
            L("| 卖家 | 挂牌 | 挂牌成交率 | 拍卖 价/身价 | 自由市场 价/身价 | 流拍后自由市场 笔 | 卖给联盟 笔 | 联盟占卖出 % | 被挖 笔 | 被挖 价/身价 | 全部(拍卖+自由) 价/身价 P25/中位/P75 |");
            L("|---|---|---|---|---|---|---|---|---|---|---|");
            void SaleRow(string name, List<SaleRec> ss)
            {
                var listed = ss.Where(x => x.Channel == "auction" || x.Channel == "unsold").ToList();
                var auc = ss.Where(x => x.Channel == "auction").ToList();
                var fre = ss.Where(x => x.Channel == "free" || x.Channel == "free-after").ToList();
                var lea = ss.Where(x => x.Channel == "league").ToList();
                var poa = ss.Where(x => x.Channel == "poach").ToList();
                var mk = auc.Concat(fre).Where(x => x.Value > 0).Select(x => x.Price / x.Value).ToList();
                int sold = auc.Count + fre.Count + lea.Count;
                L(F("| {0} | {1} | {2:F0}% | {3} | {4} | {5} | {6} | {7:F0}% | {8} | {9} | {10} / {11} / {12} |", name, listed.Count, listed.Count > 0 ? 100.0 * auc.Count / listed.Count : double.NaN,
                    Num(Median(auc.Where(x => x.Value > 0).Select(x => x.Price / x.Value))), Num(Median(fre.Where(x => x.Value > 0).Select(x => x.Price / x.Value))),
                    fre.Count(x => x.Channel == "free-after"), lea.Count, sold > 0 ? 100.0 * lea.Count / sold : double.NaN,
                    poa.Count, Num(Median(poa.Where(x => x.Value > 0).Select(x => x.Price / x.Value))), Num(Q(mk, .25)), Num(Q(mk, .5)), Num(Q(mk, .75))));
            }
            foreach (var b in bots)
            {
                var ss = new List<SaleRec>();
                foreach (var r in rows.Where(r => r.Bot == b))
                    foreach (var y in r.Run.Years.Where(y => y.Xlog != null && y.ManagedWindow))
                        ss.AddRange(y.Xlog.Sales.Where(x => x.Seller == y.ClubId));
                SaleRow(b, ss);
            }
            SaleRow("全 AI 联赛（所有俱乐部）", aiSales);
            L();
            L("### 培养回报（只记录）：卖价 / 首个赛季开始时身价");
            L();
            L("| 卖家 | 在队年数 | 笔数 | 卖价 中位 万 | 入队身价 中位 万 | 卖价/入队身价 中位 | 卖价 / 当前身价 中位 |");
            L("|---|---|---|---|---|---|---|");
            foreach (var b in new[] { "seller", "balanced", "business" }.Where(bots.Contains))
            {
                var ss = new List<SaleRec>();
                foreach (var r in rows.Where(r => r.Bot == b))
                    foreach (var y in r.Run.Years.Where(y => y.Xlog != null && y.ManagedWindow))
                        ss.AddRange(y.Xlog.Sales.Where(x => x.Seller == y.ClubId && x.Price > 0 && x.Channel != "league" && x.Channel != "poach" && !double.IsNaN(x.ValueJoin)));
                foreach (var (name, lo, hi) in new[] { ("1", 0, 1), ("2", 2, 2), ("3+", 3, 99) })
                {
                    var g = ss.Where(x => x.YearsAtClub >= lo && x.YearsAtClub <= hi).ToList();
                    L(F("| {0} | {1} | {2} | {3} | {4} | {5} | {6} |", b, name, g.Count, Wan(Median(g.Select(x => (double)x.Price))), Wan(Median(g.Select(x => x.ValueJoin))), Num(Median(g.Where(x => x.ValueJoin > 0).Select(x => x.Price / x.ValueJoin))), Num(Median(g.Where(x => x.Value > 0).Select(x => x.Price / x.Value)))));
                }
            }
            L();

            // ---- LV3 titles
            L("## 4. LV3 等：冠军与名次（目标：同一策略连续夺冠 ≤ 30%；全 AI 卫冕 ≤ 35%）");
            L();
            L("| 机器人 | 聘书 | 夺冠率 Y1-4 | Y5-8 | Y9-12 | 连冠 P(t+1 冠 / t 冠) | 平均名次 Y1-4 | Y5-8 | Y9-12 | 12 年夺冠次数 平均/最多 | 我方/AI 首发评分差 Y1-4 | Y9-12 |");
            L("|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var b in bots)
                foreach (var o in offers)
                {
                    var g = rows.Where(r => r.Bot == b && r.Offer == o).ToList();
                    Func<int, int, double> rate = (a, z) => Pct(g.SelectMany(r => r.Run.Years.Where(y => y.Year >= a && y.Year <= z)).Select(y => y.Champ == y.ClubId));
                    Func<int, int, double> rank = (a, z) => Mean(g.SelectMany(r => r.Run.Years.Where(y => y.Year >= a && y.Year <= z)).Select(y => (double)y.Fin));
                    Func<int, int, double> gap = (a, z) => Mean(g.SelectMany(r => r.Run.Years.Where(y => y.Year >= a && y.Year <= z)).Select(y => y.Raw - y.AiRaw));
                    int t = 0, rp = 0;
                    foreach (var r in g) for (int i = 0; i + 1 < r.Run.Years.Count; i++) { var a = r.Run.Years[i]; var c = r.Run.Years[i + 1]; if (a.Champ == a.ClubId) { t++; if (c.Champ == c.ClubId && c.ClubId == a.ClubId) rp++; } }
                    L(F("| {0} | {1} | {2:F1}% | {3:F1}% | {4:F1}% | {5} | {6:F2} | {7:F2} | {8:F2} | {9:F2} / {10} | {11:+0.0;-0.0} | {12:+0.0;-0.0} |", b, o, rate(1, 4), rate(5, 8), rate(9, 12), t > 0 ? F("{0:F0}% (n={1})", 100.0 * rp / t, t) : "-", rank(1, 4), rank(5, 8), rank(9, 12), g.Average(r => r.Titles), g.Max(r => r.Titles), gap(1, 4), gap(9, 12)));
                }
            L();

            // ---- league by year
            L("## 5. 全 AI 联赛逐年");
            L();
            L("| 年 | WI | 联赛 R | WI 顶到上限 % | 俱乐部资金 中位 万 | 资金 P10 万 | 资金 < 0 % | 借款 % | 工资 中位 万 | 收入/工资 中位 | 奖金/收入 % | 首发评分 | 强度 S 最高(均) | 卫冕 % | 联赛人数 | 自由池 | 退役 | 挖角成交 | 拍卖流拍 % | 每件 AI 出价 | AI 卖人 | 新秀 |");
            L("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            float wiMax = SimConfigs.Parse(SimTexts.Load(), v).League.economy.wiMax;
            for (int i = 0; i < s.LeagueYears; i++)
            {
                var ys = res.Where(r => r.AllAi.Count > i).Select(r => r.AllAi[i]).ToList();
                var cl = ys.SelectMany(y => y.Clubs).ToList();
                var wlog = ys.Select(y => y.Window).ToList();
                var prev = res.Where(r => r.AllAi.Count > i).Select(r => i == 0 ? r.Y0 : r.AllAi[i - 1]).ToList();
                int lots = wlog.Sum(w => w.Lots), unsold = wlog.Sum(w => w.Unsold), bids = wlog.Sum(w => w.LotAiBidders);
                double def = Pct(ys.Zip(prev, (a, b) => a.Champ == b.Champ));
                L(F("| Y{0} | {1:F3} | {2:F3} | {3:F0}% | {4} | {5} | {6:F0}% | {7:F1}% | {8} | {9} | {10:F0}% | {11:F1} | {12:F1} | {13:F0}% | {14:F0} | {15:F0} | {16:F1} | {17:F1} | {18:F0}% | {19:F2} | {20:F1} | {21:F1} |", i + 1,
                    Median(ys.Select(y => y.WI)), Median(wlog.Select(w => w.R)), Pct(ys.Select(y => y.WI >= wiMax - 1e-3)),
                    Wan(Median(cl.Select(c => (double)c.Funds))), Wan(Q(cl.Select(c => (double)c.Funds), .1)), Pct(cl.Select(c => c.Funds < 0)), Pct(cl.Select(c => c.Loan > 0 || c.Debt > 0)),
                    Wan(Median(cl.Select(c => (double)c.Wages))), Num(Median(cl.Where(c => c.Wages > 0).Select(c => c.Income / (double)c.Wages))), 100 * Mean(cl.Where(c => c.Income > 0).Select(c => c.Prizes / (double)c.Income)),
                    Mean(cl.Select(c => c.Raw)), Mean(ys.Select(y => y.Clubs.Max(c => c.Power))), def,
                    Mean(wlog.Select(w => (double)w.NPlayers)), Mean(wlog.Select(w => (double)w.NFree)), Mean(wlog.Select(w => (double)w.Retired)), Mean(wlog.Select(w => (double)w.PoachAccepted)),
                    lots > 0 ? 100.0 * unsold / lots : double.NaN, lots > 0 ? (double)bids / lots : double.NaN, Mean(wlog.Select(w => (double)w.Sales.Count(x => x.Price > 0))), Mean(wlog.Select(w => (double)w.Scouted))));
            }
            L();
            var titlesByClub = res.Select(r => { var d = new Dictionary<int, int>(); foreach (var y in r.AllAi) { d.TryGetValue(y.Champ, out int n); d[y.Champ] = n + 1; } return d; }).ToList();
            int Reign(SeedResult r) { int best = 0, run = 0, prev = -1; foreach (var y in r.AllAi) { run = y.Champ == prev ? run + 1 : 1; prev = y.Champ; best = Math.Max(best, run); } return best; }
            int defN = 0, defR = 0;
            foreach (var r in res) for (int i = 0; i + 1 < r.AllAi.Count; i++) { defN++; if (r.AllAi[i].Champ == r.AllAi[i + 1].Champ) defR++; }
            L(F("全 AI 卫冕率（12 年合计）{0:F1}%；有 ≥ 5 年连冠的种子 {1:F0}%；最长连冠 中位 {2}。", 100.0 * defR / Math.Max(1, defN), Pct(res.Select(r => Reign(r) >= 5)), Num(Median(res.Select(r => (double)Reign(r))))));
            L();
            L(F("王朝检查（全 AI，{0} 年）：单俱乐部最多夺冠次数 中位 {1} / P90 {2} / 最大 {3}；不同冠军数 中位 {4}。", s.LeagueYears, Num(Median(titlesByClub.Select(d => (double)d.Values.Max()))), Num(Q(titlesByClub.Select(d => (double)d.Values.Max()), .9)), titlesByClub.Max(d => d.Values.Max()), Num(Median(titlesByClub.Select(d => (double)d.Count)))));
            L();

            // ---- bench and rookies
            L("## 6. 替补心情与选拔新人（2026-11-05 新数值）");
            L();
            long benchN = res.Sum(r => r.Extras.BenchN);
            double zero = benchN > 0 ? 100.0 * res.Sum(r => r.Extras.BenchHist[0]) / benchN : double.NaN;
            double low = benchN > 0 ? 100.0 * res.Sum(r => r.Extras.BenchHist[0] + r.Extras.BenchHist[1]) / benchN : double.NaN;
            L(F("全 AI 联赛：替补平均心情 {0:F1}（首发 {1:F1}）；替补赛段里心情 = 0 占 {2:F1}%，≤ 10 占 {3:F1}%。", res.Sum(r => r.Extras.BenchSum) / Math.Max(1, benchN), res.Sum(r => r.Extras.StarterSum) / Math.Max(1, res.Sum(r => r.Extras.StarterN)), zero, low));
            L();
            L("| 机器人 | 替补赛段 | 平均心情 | 心情 = 0 % | ≤ 10 % |");
            L("|---|---|---|---|---|");
            foreach (var b in bots)
            {
                var ys = rows.Where(r => r.Bot == b).SelectMany(r => r.Run.Years).ToList();
                long n = ys.Sum(y => y.BenchN);
                L(F("| {0} | {1} | {2:F1} | {3:F1}% | {4:F1}% |", b, n, n > 0 ? ys.Sum(y => y.BenchMood) / n : double.NaN, n > 0 ? 100.0 * ys.Sum(y => y.BenchZero) / n : double.NaN, n > 0 ? 100.0 * ys.Sum(y => y.BenchLow) / n : double.NaN));
            }
            L();
            var sc = res.SelectMany(r => r.AllAi.SelectMany(y => y.Window.Scouts)).ToList();
            L("| 来源 | 人数 | 年薪 中位 万 | 年薪 P10/P90 万 | 市场年薪 中位 万 | 年薪/市场 中位 | 真实潜力 均 | 评分 均 |");
            L("|---|---|---|---|---|---|---|---|");
            void ScoutRow(string name, List<ScoutRec> g)
            {
                if (g.Count == 0) { L("| " + name + " | 0 | - | - | - | - | - | - |"); return; }
                var sal = g.Select(x => (double)x.Salary).ToList();
                L(F("| {0} | {1} | {2} | {3} / {4} | {5} | {6} | {7:F1} | {8:F1} |", name, g.Count, Wan(Median(sal)), Wan(Q(sal, .1)), Wan(Q(sal, .9)), Wan(Median(g.Select(x => x.Market))), Num(Median(g.Where(x => x.Market > 0).Select(x => x.Salary / x.Market))), Mean(g.Select(x => x.Potential)), Mean(g.Select(x => x.Rating))));
            }
            ScoutRow("全 AI 联赛", sc);
            foreach (var b in new[] { "scout", "seller" }.Where(bots.Contains))
            {
                var g = new List<ScoutRec>();
                foreach (var r in rows.Where(r => r.Bot == b)) foreach (var y in r.Run.Years.Where(y => y.Xlog != null)) g.AddRange(y.Xlog.Scouts.Where(x => x.Club == y.ClubId));
                ScoutRow(b, g);
            }
            L();
            return sb.ToString();
        }

        private static void WriteRaw(List<SeedResult> res, string dir, string tag)
        {
            Directory.CreateDirectory(dir);
            var inv = CultureInfo.InvariantCulture;
            using (var w = new StreamWriter(Path.Combine(dir, "player-years" + tag + ".tsv")))
            {
                w.WriteLine("seed\toffer\tbot\tyear\tclub\tfin\ttitle\tfunds_start\tfunds\tmin_trace\tincome\twages\tprize\tsp\tlive\tbiz\tmedia\twb_start\twb_end\tfire\tcrisis\tfired\traw\tai_raw\tpower\troster\tplaces\tpoach_recv\tpoach_lost\tbought");
                foreach (var r in res) foreach (var kv in r.Runs) foreach (var y in kv.Value.Years)
                    w.WriteLine(string.Join("\t", r.Seed, kv.Key.Item1, kv.Key.Item2, y.Year, y.ClubId, y.Fin, y.Champ == y.ClubId ? 1 : 0, y.FundsStart, y.Funds, y.Trace.Min(), y.Income, y.Wages, y.Prize, y.Sp, y.Live, y.Biz, y.MediaIncome, y.WbStart, y.WbEnd, y.Fire, y.CrisisSegs, y.Fired ? 1 : 0, y.Raw.ToString("F2", inv), y.AiRaw.ToString("F2", inv), y.Power.ToString("F2", inv), y.Roster, string.Join(",", y.Places), y.PoachRecv, y.PoachLost, y.Bought));
            }
            using (var w = new StreamWriter(Path.Combine(dir, "ai-club-years" + tag + ".tsv")))
            {
                w.WriteLine("seed\tyear\tclub\tfin\tchamp\twi\tr\tfunds\tincome\twages\tprize\tdebt\tloan\traw\tpower\troster");
                foreach (var r in res) foreach (var y in r.AllAi) foreach (var c in y.Clubs)
                    w.WriteLine(string.Join("\t", r.Seed, y.Year, c.Id, c.Fin, y.Champ == c.Id ? 1 : 0, y.WI.ToString("F4", inv), y.Window.R.ToString("F4", inv), c.Funds, c.Income, c.Wages, c.Prizes, c.Debt, c.Loan, c.Raw.ToString("F2", inv), c.Power.ToString("F2", inv), c.Roster));
            }
            using (var w = new StreamWriter(Path.Combine(dir, "sales" + tag + ".tsv")))
            {
                w.WriteLine("seed\tsource\toffer\tbot\tyear\tseller\tbuyer\tchannel\tprice\tvalue\tvalue_join\tyears_at_club\tage\tretiree\tseller_is_player");
                void Dump(long seed, string src, string o, string b, int year, int me, IEnumerable<SaleRec> ss)
                {
                    foreach (var x in ss) w.WriteLine(string.Join("\t", seed, src, o, b, year, x.Seller, x.Buyer, x.Channel, x.Price, x.Value.ToString("F0", inv), x.ValueJoin.ToString("F0", inv), x.YearsAtClub, x.Age, x.Retiree ? 1 : 0, x.Seller == me ? 1 : 0));
                }
                foreach (var r in res)
                {
                    foreach (var y in r.AllAi) Dump(r.Seed, "ai", "-", "-", y.Year, -1, y.Window.Sales);
                    foreach (var kv in r.Runs) foreach (var y in kv.Value.Years.Where(y => y.Xlog != null)) Dump(r.Seed, "bot", kv.Key.Item1.ToString(), kv.Key.Item2, y.Year, y.ClubId, y.Xlog.Sales.Where(x => x.Seller == y.ClubId));
                }
            }
        }
    }
}
