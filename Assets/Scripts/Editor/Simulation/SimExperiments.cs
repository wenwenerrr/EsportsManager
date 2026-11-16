using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using EsportsManager.Leagues;
using static EsportsManager.EditorTools.Simulation.SimMath;

namespace EsportsManager.EditorTools.Simulation
{
    /// <summary>
    /// Config-only experiments behind the report's recommendations (story 014: "do not change tuning values -- report"): each
    /// variant changes ONE shipped knob in memory (SimVariant.X*) and runs the all-AI league plus three bots, so the effect of a
    /// proposed change is measured on the same seeds as the baseline. Assets/Data is never written.
    /// </summary>
    public static class SimExperiments
    {
        /// <summary>The variants run (baseline first).</summary>
        public static readonly SimVariant[] Variants = { SimVariant.Shipped, SimVariant.XWiRef100, SimVariant.XOpenSalary1, SimVariant.XHonor04WiRef100 };

        /// <summary>Bots of the experiment runs (strongest plan, the rest-timing plan, the reference plan).</summary>
        public static readonly string[] Bots = { "balanced", "greedy", "prerest" };

        private static string F(string fmt, params object[] a) => string.Format(CultureInfo.InvariantCulture, fmt, a);

        private static string Label(SimVariant v)
        {
            switch (v)
            {
                case SimVariant.Shipped: return "发布配置";
                case SimVariant.XHonor04: return "荣誉系数 h 0.4";
                case SimVariant.XOpenSalary1: return "开局年薪 ×1.0";
                case SimVariant.XFloor2: return "AI floor 基数 2";
                case SimVariant.XWiRef0931: return "R_ref 0.931";
                case SimVariant.XWiRef100: return "R_ref 1.0";
                case SimVariant.XOpen1WiRef100: return "开局 ×1.0 + R_ref 1.0";
                case SimVariant.XOpen1Honor055: return "开局 ×1.0 + h 0.55";
                case SimVariant.XOpen1Honor055WiRef100: return "开局 ×1.0 + h 0.55 + R_ref 1.0";
                case SimVariant.XHonor04WiRef100: return "h 0.4 + R_ref 1.0";
                default: return v.ToString();
            }
        }

        /// <summary>Runs every variant on <paramref name="seeds"/> and returns the Markdown section; <paramref name="raw"/> gets the results per variant.</summary>
        public static string Run(SimTexts texts, IList<long> seeds, int workers, Action<SimVariant, List<SeedResult>> raw = null, IList<SimVariant> variants = null)
        {
            var list = variants ?? Variants;
            var opt = new SimOptions { Bots = Bots.ToList(), PlayYears = 3, LeagueYears = 5, Samples = false, Workers = workers };
            var res = new List<(SimVariant V, List<SeedResult> R, double Sec)>();
            foreach (var v in list)
            {
                var sw = Stopwatch.StartNew();
                var r = SimRunner.RunBatch(texts, v, seeds, opt);
                res.Add((v, r, sw.Elapsed.TotalSeconds));
                raw?.Invoke(v, r);
            }
            var sb = new StringBuilder();
            sb.AppendLine("# 平衡实验（Story 014，单旋钮、内存中修改，Assets/Data 未改）");
            sb.AppendLine();
            sb.AppendLine(F("> 种子 {0}–{1}（{2} 个）；每个变体：全 AI 联赛（预热 + 5 年）+ 机器人 {3} × 3 份聘书 × 3 年。只改一个旋钮，其他与发布配置相同；同一种子编号，便于逐列比较。耗时：{4}。",
                seeds.First(), seeds.Last(), seeds.Count, string.Join(" / ", Bots), string.Join("，", res.Select(x => F("{0} {1:F0} 秒", Label(x.V), x.Sec)))));
            sb.AppendLine();
            sb.AppendLine("| 指标 | " + string.Join(" | ", res.Select(x => Label(x.V))) + " |");
            sb.AppendLine("|---|" + string.Concat(Enumerable.Repeat("---|", res.Count)));
            void Row(string name, Func<List<SeedResult>, string> f) => sb.AppendLine("| " + name + " | " + string.Join(" | ", res.Select(x => f(x.R))) + " |");

            int ny = 5;
            Row("预热年 AI 收入/工资 中位数", R => F("{0:F2}", Q(R.SelectMany(r => r.Y0.Clubs).Select(c => c.Income / (double)Math.Max(1, c.Wages)), .5)));
            Row("WI Y1..Y5（中位数）", R => string.Join(" ", Enumerable.Range(0, ny).Select(i => F("{0:F3}", Median(R.Select(r => r.AllAi[i].WI))))));
            Row("联赛 R Y1..Y5（中位数）", R => string.Join(" ", Enumerable.Range(0, ny).Select(i => F("{0:F3}", Median(R.Select(r => r.AllAi[i].Window.R))))));
            Row("AI 年末资金 ≥ floor 的俱乐部年 % Y1..Y5", R => string.Join(" ", Enumerable.Range(0, ny).Select(i => F("{0:F0}", Pct(R.SelectMany(r => r.AllAi[i].Clubs).Select(c => c.Funds >= c.Floor))))));
            Row("AI 年末资金 − floor ≥ 30 万 %（付得起一笔典型转会费）Y1..Y5", R => string.Join(" ", Enumerable.Range(0, ny).Select(i => F("{0:F0}", Pct(R.SelectMany(r => r.AllAi[i].Clubs).Select(c => c.Funds - c.Floor >= 300000))))));
            Row("AI 挖角报价 / 年 Y1..Y5（平均）", R => string.Join(" ", Enumerable.Range(0, ny).Select(i => F("{0:F2}", R.Average(r => r.AllAi[i].Window.PoachOffers)))));
            Row("LV7c AI 挖角报价 / 年（5 年平均）", R => F("{0:F2}", R.SelectMany(r => r.AllAi).Average(y => y.Window.PoachOffers)));
            Row("XV2 玩家年 ≥ 1 个挖角报价（3 个机器人）", R => F("{0:F1}%", PoachShare(R, false)));
            Row("XV2 冠军年 ≥ 1 个挖角报价", R => F("{0:F1}%", PoachShare(R, true)));
            Row("XV4a 流拍率 / XV4b AI 出价方 / 件", R => { var x = R.SelectMany(r => r.AllAi).Select(y => y.Window).ToList(); double lots = x.Sum(w => w.Lots); return F("{0:F1}% / {1:F2}", 100 * x.Sum(w => w.Unsold) / Math.Max(1, lots), x.Sum(w => w.LotAiBidders) / Math.Max(1, lots)); });
            Row("XV3 AI 之间成交 / 年", R => F("{0:F2}", R.SelectMany(r => r.AllAi).Average(y => (double)(y.Window.AiAiPoach + y.Window.AiAiListed))));
            Row("LV7a AI 借款俱乐部年", R => F("{0:F1}%", Pct(R.SelectMany(r => r.AllAi).SelectMany(y => y.Clubs).Select(c => c.Loan > 0 || c.Debt > 0))));
            Row("AI 训练点 / 俱乐部·赛段（全 AI Y1-5）", R => F("{0:F2}", R.SelectMany(r => r.AllAi).SelectMany(y => y.Clubs).Sum(c => (double)c.Tp) / Math.Max(1, R.SelectMany(r => r.AllAi).SelectMany(y => y.Clubs).Sum(c => (double)c.Segs))));
            Row("LV8a AI 首发平均评分 Y0 → Y5", R => F("{0:F1} → {1:F1}", R.Average(r => r.Y0.Clubs.Average(c => c.Raw)), R.Average(r => r.AllAi[ny - 1].Clubs.Average(c => c.Raw))));
            Row("预热年转会期 重谈 / 队、中位要价比、≥ 2× 占比、同意 %", R => Reneg(R.SelectMany(r => r.Y0.Window.Reneg).ToList(), R.Count * 8.0));
            Row("第 1 年转会期（全 AI）同上", R => Reneg(R.SelectMany(r => r.AllAi[0].Window.Reneg).ToList(), R.Count * 8.0));
            Row("玩家第一个转会期 同上（每个机器人年）", R => { var runs = R.SelectMany(r => r.Runs.Values).Where(run => run.Years.Count > 0 && run.Years[0] != null).ToList(); return Reneg(runs.SelectMany(run => run.Years[0].Xlog.Reneg.Where(q => q.Club == run.ClubId)).ToList(), Math.Max(1, runs.Count)); });
            Row("EV2b 第一年冠军 Y2/Y1 工资（全 AI / 机器人）", R => { var wr = new List<double>(); foreach (var r in R) { var ch = r.AllAi[0].Clubs.First(c => c.Fin == 1); wr.Add(r.AllAi[1].Clubs.First(c => c.Id == ch.Id).Wages / (double)Math.Max(1, ch.Wages)); }
                var wp = R.SelectMany(r => r.Runs.Values).Where(run => run.FiredYear == 0 && run.Years[0] != null && run.Years[0].Fin == 1 && run.Years[1] != null).Select(run => run.Years[1].Wages / (double)Math.Max(1, run.Years[0].Wages)).ToList();
                return F("{0:F2} / {1:F2}", Q(wr, .5), Q(wp, .5)); });
            Row("冠军率 balanced / greedy / prerest（Y1-3）", R => string.Join(" / ", Bots.Select(b => F("{0:F1}", Pct(R.SelectMany(r => r.Runs.Values.Where(run => run.Bot == b)).SelectMany(run => new[] { 1, 2, 3 }.Select(yi => SimMetrics.Eff(run, yi).Title == 1)))))));
            Row("EV3 balanced 第 2 年收入/工资 中位数", R => F("{0:F2}", Q(R.SelectMany(r => r.Runs.Values.Where(run => run.Bot == "balanced" && run.FiredYear == 0 && run.Years[1] != null)).Select(run => run.Years[1].Income / (double)Math.Max(1, run.Years[1].Wages)), .5)));
            Row("被解雇（3 个机器人，3 年内）", R => F("{0:F1}%", Pct(R.SelectMany(r => r.Runs.Values).Select(run => run.FiredYear > 0))));
            Row("LV3b 全 AI 卫冕率 / 卫冕冠军年媒体邀约接受率", R => { var rep = new List<bool>(); foreach (var r in R) for (int i = 0; i + 1 < r.AllAi.Count; i++) rep.Add(r.AllAi[i].Champ == r.AllAi[i + 1].Champ);
                var d = R.SelectMany(r => r.AllAi).SelectMany(y => y.Clubs).Where(c => c.Defending).ToList(); return F("{0:F1}% / {1:F0}%", Pct(rep), 100.0 * d.Sum(c => c.MediaAccepted) / Math.Max(1, d.Sum(c => c.MediaOffered))); });
            Row("被解雇（3 个机器人，2 年内 / 3 年内）", R => F("{0:F1}% / {1:F1}%", Pct(R.SelectMany(r => r.Runs.Values).Select(run => run.FiredYear > 0 && run.FiredYear <= 2)), Pct(R.SelectMany(r => r.Runs.Values).Select(run => run.FiredYear > 0))));
            Row("挂牌流拍自动卖给联赛 / 转会期（全 AI）", R => F("{0:F2}", R.SelectMany(r => r.AllAi).Average(y => (double)y.Window.UnsoldSales)));
            Row("TV1 联赛人数 min/中位/max；自由池 max", R => { var x = R.SelectMany(r => r.AllAi).Select(y => y.Window).ToList(); var n = x.Select(w => (double)w.NPlayers).ToList(); return F("{0:F0}/{1:F0}/{2:F0}; {3}", n.Min(), Math.Floor(Q(n, .5)), n.Max(), x.Max(w => w.NFree)); });
            Row("TV1 联赛人数 Y1..Y5（中位数）", R => string.Join(" ", Enumerable.Range(0, ny).Select(i => F("{0:F0}", Median(R.Select(r => (double)r.AllAi[i].Window.NPlayers))))));
            Row("AI 名单人数 Y1..Y5（平均）", R => string.Join(" ", Enumerable.Range(0, ny).Select(i => F("{0:F2}", R.SelectMany(r => r.AllAi[i].Clubs).Average(c => c.Roster)))));
            sb.AppendLine();
            return sb.ToString();
        }

        private static string Reneg(List<RenegSample> s, double per)
        {
            if (s.Count == 0) return "0";
            var v = s.Select(q => q.Ratio).ToList();
            return F("{0:F2}、{1:F2}×、{2:F0}%、{3:F0}%", s.Count / per, Median(v), Pct(v.Select(t => t >= 2)), Pct(s.Select(q => q.Agreed)));
        }

        private static double PoachShare(List<SeedResult> R, bool champs)
        {
            var hit = new List<bool>();
            foreach (var run in R.SelectMany(r => r.Runs.Values))
                for (int yi = 1; yi <= 3; yi++)
                {
                    if (run.FiredYear > 0 && run.FiredYear <= yi) break;
                    var y = run.Years[yi - 1];
                    if (y == null) break;
                    if (champs && y.Fin != 1) continue;
                    hit.Add(y.PoachRecv >= 1);
                }
            return Pct(hit);
        }
    }
}
