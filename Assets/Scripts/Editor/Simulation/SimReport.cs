using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using EsportsManager.Leagues;
using static EsportsManager.EditorTools.Simulation.SimMath;

namespace EsportsManager.EditorTools.Simulation
{
    /// <summary>A Python prototype batch read from tools/sim/results5/py_&lt;name&gt;.tsv (written by the story-014 dump script).</summary>
    public sealed class PyBatch
    {
        /// <summary>Label shown in the report.</summary>
        public string Label;
        /// <summary>analyze5 rows (id, item, measured, target, verdict), same order as SimMetrics.Analyze.</summary>
        public List<string[]> Rows = new List<string[]>();
        /// <summary>Per-bot: title %, Y1 strong / mid / weak %, mean rank, top-4 %, bankrupt by Y2 / Y3 %.</summary>
        public Dictionary<string, double[]> Bots = new Dictionary<string, double[]>();
        /// <summary>Median yearly league R with WI frozen (pass 1), NaN when unknown.</summary>
        public double RRef = double.NaN;

        /// <summary>Reads a TSV (null when the file is missing).</summary>
        public static PyBatch Load(string tsv, string label, string log = null)
        {
            if (!File.Exists(tsv)) return null;
            var b = new PyBatch { Label = label };
            foreach (var line in File.ReadAllLines(tsv))
            {
                var f = line.Split('\t');
                if (f[0] == "ROW" && f.Length >= 6) b.Rows.Add(f.Skip(1).Take(5).ToArray());
                else if (f[0] == "BOT" && f.Length >= 10) b.Bots[f[1]] = f.Skip(2).Take(8).Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            }
            if (log != null && File.Exists(log))
            {
                var m = Regex.Match(File.ReadAllText(log), @"median league R ([0-9.]+)");
                if (m.Success) b.RRef = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            }
            return b;
        }

        /// <summary>The row with the same id at the same index (rows are emitted in the same order), or null.</summary>
        public string[] Row(int index, string id) => index < Rows.Count && Rows[index][0] == id ? Rows[index] : null;
    }

    /// <summary>Everything one report needs.</summary>
    public sealed class SimReportInput
    {
        /// <summary>Report date (file name), seeds, run settings.</summary>
        public string Date; public IList<long> Seeds; public SimOptions Options;
        /// <summary>The shipped batch, the WI-frozen all-AI batch (R_ref), the fixG-parity batch (optional).</summary>
        public List<SeedResult> Shipped, Frozen, Parity;
        /// <summary>Formula-level checks with the shipped config and with the parity config.</summary>
        public SimMatchOnly.Result MatchOnly, MatchOnlyParity;
        /// <summary>Python batches (optional).</summary>
        public PyBatch PyFixG, PyCur;
        /// <summary>Shipped scouting cost, R_ref and other knobs shown in the header.</summary>
        public float ScoutCost, WiRef, StarLabelLead; public int PoachOffers, YouthCount; public float ScoutTMax; public double CycleS, KappaS;
        /// <summary>Wall-clock seconds per batch, determinism check text.</summary>
        public double SecShipped, SecFrozen, SecParity; public string Determinism = "";
    }

    /// <summary>Writes production/qa/sim/sim-report-&lt;date&gt;.md (Markdown tables, PASS / FAIL, C# vs Python columns).</summary>
    public static class SimReport
    {
        private static string F(string fmt, params object[] a) => string.Format(CultureInfo.InvariantCulture, fmt, a);
        private static readonly OfferTier[] Offers = { OfferTier.Strong, OfferTier.Mid, OfferTier.Weak };

        /// <summary>Port tolerances (absolute, in each row's first number) used for the parity check.</summary>
        public static readonly Dictionary<string, double> Tolerance = new Dictionary<string, double>
        {
            ["BV4a / CD"] = 4, ["BV4b / CD"] = 2, ["BV4c / CD"] = 4, ["LV9 / CD"] = 6, ["LV9 (info)"] = 6, ["EV4 / CD"] = 2, ["CD fun"] = 6,
            ["LV3a / CD"] = 10, ["LV3b"] = 6, ["LV2 / CD"] = 3, ["LV2"] = 3, ["CD cycle"] = 0.02, ["XV2 / CD"] = 5, ["XV2"] = 8,
            ["XV3 / CD"] = 0.8, ["XV4a"] = 8, ["XV4b / LV7b"] = 0.3, ["LV7c"] = 0.3, ["LV7a"] = 3, ["LV8a / CD"] = 2, ["LV8b"] = 0.1,
            ["LV4"] = 0.3, ["LV5"] = 8, ["LV6"] = 0.05, ["LV1 (restated)"] = 0.4, ["GV2"] = 5, ["GV3 (restated)"] = 0.4, ["GV4"] = 0.6,
            ["EV1 (restated)"] = 2, ["EV2a"] = 2, ["EV2b / XV1"] = 0.1, ["EV3 (balanced)"] = 0.06, ["EV3 (ai)"] = 0.06, ["EV5"] = 0.04,
            ["TV1"] = 4, ["TV2"] = 3, ["TV3"] = 4,
        };

        /// <summary>The first number in a measured string (the comparison basis of a Python row).</summary>
        public static double FirstNumber(string s)
        {
            if (s == null) return double.NaN;
            var m = Regex.Match(s, @"[-+]?\d+(\.\d+)?");
            return m.Success ? double.Parse(m.Value, CultureInfo.InvariantCulture) : double.NaN;
        }

        /// <summary>Writes the report; returns its path.</summary>
        public static string Write(SimReportInput x, string dir)
        {
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "sim-report-" + x.Date + ".md");
            File.WriteAllText(path, Build(x), new UTF8Encoding(false));
            return path;
        }

        /// <summary>The report text.</summary>
        public static string Build(SimReportInput x)
        {
            var sb = new StringBuilder();
            var R = x.Shipped;
            var rows = SimMetrics.Analyze(R, x.ScoutCost);
            var bots = SimMetrics.BotTable(R, SimBot.All);
            int nSeeds = R.Count;
            sb.AppendLine("# 自动模拟器与平衡验证报告（Story 014）");
            sb.AppendLine();
            sb.AppendLine(F("> 生成：{0}。本节以下内容由 `Assets/Scripts/Editor/Simulation/` 自动生成（重跑：Unity 菜单 Tools/Simulation，或 `-executeMethod EsportsManager.EditorTools.Simulation.SimEntry.RunBatch`）；最后的“结论与建议”为人工分析。", x.Date));
            sb.AppendLine();
            sb.AppendLine("## 0. 运行设置");
            sb.AppendLine();
            sb.AppendLine(F("- 规则：2026-10-30 版（冠军疲劳 → **媒体邀约**；破产 → **财务危机 → 被解雇 → 新聘书继续**；挂牌流拍自动以身价 × 0.6 卖给联赛）。机器人被解雇后接受最强的一份解雇聘书继续，因此“名次 / 冠军”按每年总决赛时执教的俱乐部计（原型里破产 = 第 8 名）\n- **C# 无界面模拟器**：真实游戏代码（`LeagueWorld` 生成 / 预热 / 聘书 / 接手 / 赛段流水线、`SeasonFlow` 赛事、`TransferWindow` 全部玩家决策走公开 API、`LeagueAi`），玩家俱乐部由 16 个机器人操作（移植自 `tools/sim/sim5.py` fixG）"));
            sb.AppendLine(F("- 种子 {0}–{1}（{2} 个）× 预热 + {3} 年 × 3 份聘书（强 / 中 / 弱）× {4} 个机器人；另有全 AI 联赛 {5} 年（TV / LV / XV 指标）", x.Seeds.First(), x.Seeds.Last(), nSeeds, x.Options.PlayYears, x.Options.Bots.Count, x.Options.LeagueYears));
            sb.AppendLine(F("- 配置 = `Assets/Data` 发布值：克制 s {0}、κ_s {1}、每队挖角报价 {2}、青训 {3}、选拔 t_max {4}、R_ref {5}、明星标签门槛 {6}", x.CycleS, x.KappaS, x.PoachOffers, x.YouthCount, x.ScoutTMax, x.WiRef, x.StarLabelLead));
            sb.AppendLine(F("- 对照：**Py fixG** = `tools/sim/run_fixG.py`（2026-10-27 原型，同样 120 个种子编号）；**Py 当前** = fixG + s 0.22 / κ_s 0.025 / 8 青训 / t_max 0.10（只改配置的部分；2 次挖角、留人 max 规则等代码改动 Python 没有）。种子编号相同但随机数实现不同，只能统计一致，不能逐局一致"));
            sb.AppendLine(F("- 耗时：发布配置 {0:F0} 秒，WI 冻结 {1:F0} 秒{2}；{3}", x.SecShipped, x.SecFrozen, x.Parity != null ? F("，fixG 对照配置 {0:F0} 秒", x.SecParity) : "", x.Determinism));
            int bad = R.Sum(r => r.Runs.Values.Sum(v => v.InvalidPlans)), fb = R.Sum(r => r.Runs.Values.Sum(v => v.WindowFallbacks));
            bool warm = R.All(r => r.WarmupsIdentical);
            sb.AppendLine(F("- 自检：机器人被拒的计划 {0} 次；转会期卡住交给 AI 规则 {1} 次；每个机器人世界的预热与全 AI 预热完全相同（状态哈希）：{2}", bad, fb, warm ? "是" : "**否**"));
            sb.AppendLine();

            // ---- per-bot table
            sb.AppendLine("## 1. 各机器人结果（3 份聘书合并；冠军 = 年度总决赛冠军；破产 = 游戏结束）");
            sb.AppendLine();
            sb.AppendLine("| bot | 冠军率 Y1-3 C# | Py fixG | Py 当前 | Y1 冠军率 强/中/弱 C# | Py fixG | 平均名次 C# | Py fixG | 前四 C# | 被解雇 Y2 / Y3 C# | 破产 Py fixG |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var b in bots)
            {
                double[] pf = x.PyFixG != null && x.PyFixG.Bots.TryGetValue(b.Bot, out var v1) ? v1 : null;
                double[] pc = x.PyCur != null && x.PyCur.Bots.TryGetValue(b.Bot, out var v2) ? v2 : null;
                sb.AppendLine(F("| {0} | {1:F1} | {2} | {3} | {4:F1}/{5:F1}/{6:F1} | {7} | {8:F2} | {9} | {10:F0} | {11:F1}% / {12:F1}% | {13} |",
                    b.Bot, b.Title, pf != null ? F("{0:F1}", pf[0]) : "n/a", pc != null ? F("{0:F1}", pc[0]) : "n/a",
                    b.Y1[0], b.Y1[1], b.Y1[2], pf != null ? F("{0:F1}/{1:F1}/{2:F1}", pf[1], pf[2], pf[3]) : "n/a",
                    b.Rank, pf != null ? F("{0:F2}", pf[4]) : "n/a", b.Top4, b.Bk2, b.Bk3, pf != null ? F("{0:F1}% / {1:F1}%", pf[6], pf[7]) : "n/a"));
            }
            sb.AppendLine();
            foreach (var l in SimMetrics.Details(R)) sb.AppendLine("- " + l);
            sb.AppendLine();

            // ---- main table
            sb.AppendLine("## 2. 平衡验证总表（全系统；六份 GDD + 创意总监目标）");
            sb.AppendLine();
            sb.AppendLine("| id | 项目 | 目标 | C# 测量 | C# | Py fixG 测量 | fixG | Py 当前 | 当前 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var pf = x.PyFixG?.Row(i, r.Id); var pc = x.PyCur?.Row(i, r.Id);
                sb.AppendLine(F("| {0} | {1} | {2} | {3} | **{4}** | {5} | {6} | {7} | {8} |", r.Id, Esc(r.Item), Esc(r.Target), Esc(r.Measured), r.Verdict,
                    pf != null ? Esc(pf[2]) : "n/a", pf != null ? pf[4] : "", pc != null ? Esc(pc[2]) : "n/a", pc != null ? pc[4] : ""));
            }
            int pass = rows.Count(r => r.Verdict == "PASS"), fail = rows.Count(r => r.Verdict == "FAIL");
            sb.AppendLine();
            sb.AppendLine(F("C#：PASS {0}，FAIL {1}{2}{3}", pass, fail,
                x.PyFixG != null ? F("；Py fixG：PASS {0}，FAIL {1}", x.PyFixG.Rows.Count(r => r[4] == "PASS"), x.PyFixG.Rows.Count(r => r[4] == "FAIL")) : "",
                x.PyCur != null ? F("；Py 当前：PASS {0}，FAIL {1}", x.PyCur.Rows.Count(r => r[4] == "PASS"), x.PyCur.Rows.Count(r => r[4] == "FAIL")) : ""));
            sb.AppendLine();

            // ---- match-only
            var mo = x.MatchOnly;
            sb.AppendLine("## 3. 单场模型与公式层（match.md BV1–BV3、BV5；growth.md GV1、GV5；游戏自己的 MatchFormulas / GrowthSystem）");
            sb.AppendLine();
            sb.AppendLine(F("完整示例自检（s {0}）：S_A {1:F3}/{2:F3}/{3:F3}（文档 66.296/61.236/56.322），S_B {4:F3}/{5:F3}/{6:F3}（57.849/62.909/69.583），Base {7:F3}（文档在 s 0.22 下 −1.452），A 入侵 vs B 发育 p₀ {8:F3}",
                mo.S, mo.ExSA[0], mo.ExSA[1], mo.ExSA[2], mo.ExSB[0], mo.ExSB[1], mo.ExSB[2], mo.ExBase, mo.ExP0));
            sb.AppendLine();
            sb.AppendLine("| id | 项目 | 目标 | C#（发布 s 0.22、κ_s 0.025） | C#（fixG s 0.25、κ_s 0.03） | 结论 |");
            sb.AppendLine("|---|---|---|---|---|---|");
            var mp = x.MatchOnlyParity;
            string B1(SimMatchOnly.Result m) => m == null ? "n/a" : F("E>L {0:F3} / M>E {1:F3} / L>M {2:F3}；对均衡 {3:F3}/{4:F3}/{5:F3}", m.Bv1["EvL"], m.Bv1["MvE"], m.Bv1["LvM"], m.Bv1["Evbal"], m.Bv1["Mvbal"], m.Bv1["Lvbal"]);
            var cyc = new[] { mo.Bv1["EvL"], mo.Bv1["MvE"], mo.Bv1["LvM"] };
            var bal = new[] { mo.Bv1["Evbal"], mo.Bv1["Mvbal"], mo.Bv1["Lvbal"] };
            bool bv1 = cyc.All(v => v >= 0.51 && v <= 0.55) && cyc.Max() - cyc.Min() <= 0.02 && bal.All(v => v >= 0.47 && v <= 0.53);
            sb.AppendLine(F("| BV1 | 克制方均衡胜率（b = 9，每组 1000 对） | 三组 0.51–0.55，差 ≤ 0.02；对均衡 0.47–0.53 | {0} | {1} | **{2}** |", B1(mo), B1(mp), bv1 ? "PASS" : "FAIL"));
            sb.AppendLine(F("| BV1 (记录) | b = 12 / b = 0 | 记录 | b12 E>L {0:F3} M>E {1:F3} L>M {2:F3}；b0 {3:F3}/{4:F3}/{5:F3} | | INFO |", mo.Bv1b12["EvL"], mo.Bv1b12["MvE"], mo.Bv1b12["LvM"], mo.Bv1b0["EvL"], mo.Bv1b0["MvE"], mo.Bv1b0["LvM"]));
            bool bv2 = mo.Bv2Mean >= 0.02 && mo.Bv2Mean <= 0.08 && mo.Bv2Max <= mo.Bv2Budget + 1e-9;
            sb.AppendLine(F("| BV2 | 己方三种战术 p₀ 的 max − min（每个 B 战术） | 平均 0.02–0.08，最大 ≤ 预算对应 {0:F4} | 平均 {1:F4}，最大 {2:F4}（b 0 平均 {3:F4}） | {4} | **{5}** |",
                mo.Bv2Budget, mo.Bv2Mean, mo.Bv2Max, mo.Bv2MeanB0, mp == null ? "n/a" : F("平均 {0:F4}，最大 {1:F4}", mp.Bv2Mean, mp.Bv2Max), bv2 ? "PASS" : "FAIL"));
            sb.AppendLine(F("| BV3 | 三阶段平均差 3 / 5 / 10 的均衡 p₀（同战术） | 参考 0.62 / 0.70 / 0.82 | {0:F3} / {1:F3} / {2:F3}（同战术 {3:F3} / {4:F3} / {5:F3}） | {6} | INFO |",
                mo.Bv3Eq[0], mo.Bv3Eq[1], mo.Bv3Eq[2], mo.Bv3Same[0], mo.Bv3Same[1], mo.Bv3Same[2], mp == null ? "n/a" : F("{0:F3} / {1:F3} / {2:F3}", mp.Bv3Eq[0], mp.Bv3Eq[1], mp.Bv3Eq[2])));
            sb.AppendLine(F("| BV5 | 同一阵容压力 50 → 20 的单局 p₀ 提升 | ≤ 4 个百分点 | 平均 +{0:F2}，最大 +{1:F2} 个百分点 | {2} | **{3}** |",
                100 * mo.Bv5Mean, 100 * mo.Bv5Max, mp == null ? "n/a" : F("平均 +{0:F2}，最大 +{1:F2}", 100 * mp.Bv5Mean, 100 * mp.Bv5Max), 100 * mo.Bv5Max <= 4 ? "PASS" : "FAIL"));
            sb.AppendLine(F("| GV1 | 21 岁潜力 65、每年 6 点练一个阶段：第一年阶段涨幅 | +8～13 | 最小 {0:F2}，最大 {1:F2}，平均 {2:F2}（打野前期带重点维度 3 年：{3:F2} / {4:F2} / {5:F2}） | {6} | **{7}** |",
                mo.Gv1Min, mo.Gv1Max, mo.Gv1Mean, mo.Gv1JungleE[0], mo.Gv1JungleE[1], mo.Gv1JungleE[2], mp == null ? "n/a" : F("平均 {0:F2}", mp.Gv1Mean), mo.Gv1Min >= 8 && mo.Gv1Max <= 13 ? "PASS" : "FAIL"));
            int gv5ok = mo.Gv5.Count(g => g.DG >= 0.6 - 1e-9 && g.DG <= 0.9 + 1e-9);
            sb.AppendLine(F("| GV5 | 每个绝活单独给 A 方（完整示例，A 入侵、B 发育）的 ΔG | 0.6–0.9 | {0}/{1} 在范围内（明细见第 4 节） | {2} | **{3}** |",
                gv5ok, mo.Gv5.Count, mp == null ? "n/a" : F("{0}/{1}", mp.Gv5.Count(g => g.DG >= 0.6 - 1e-9 && g.DG <= 0.9 + 1e-9), mp.Gv5.Count), gv5ok == mo.Gv5.Count ? "PASS" : "FAIL"));
            sb.AppendLine();

            // ---- re-measured * values
            sb.AppendLine("## 4. 复测文档中标 * / “014 重测”的数值");
            sb.AppendLine();
            sb.AppendLine("| 项目 | 文档原值 | C# 复测（发布配置） | Python 当前值 | 说明 |");
            sb.AppendLine("|---|---|---|---|---|");
            sb.AppendLine(F("| BV1（s 0.22） | 约 0.52* | E>L {0:F3}、M>E {1:F3}、L>M {2:F3} | 见第 3 节 | 1000 对 / 组，种子 1 |", mo.Bv1["EvL"], mo.Bv1["MvE"], mo.Bv1["LvM"]));
            sb.AppendLine(F("| BV5（κ_s 0.025） | 约 +1.7* 个百分点 | 平均 +{0:F2}、最大 +{1:F2} | — | |", 100 * mo.Bv5Mean, 100 * mo.Bv5Max));
            MetricRow Find(string id, string itemStart) => rows.FirstOrDefault(r => r.Id == id && r.Item.StartsWith(itemStart, StringComparison.Ordinal));
            string Py(PyBatch b, string id, string itemStart) { if (b == null) return "n/a"; var r = b.Rows.FirstOrDefault(q => q[0] == id && q[1].StartsWith(itemStart, StringComparison.Ordinal)); return r == null ? "n/a" : Esc(r[2]) + " " + r[4]; }
            var b4c = Find("BV4c / CD", "prerest");
            sb.AppendLine(F("| BV4 赛前休息优势（κ_s 0.025） | fixG +5.3 个百分点（κ_s 0.03） | {0} **{1}** | {2} | |", Esc(b4c.Measured), b4c.Verdict, Py(x.PyCur, "BV4c / CD", "prerest")));
            double rC = Median(x.Frozen.SelectMany(r => r.AllAi.Select(y => y.Window.R)));
            var byYear = Enumerable.Range(0, x.Frozen[0].AllAi.Count).Select(i => Median(x.Frozen.Select(r => r.AllAi[i].Window.R))).ToList();
            sb.AppendLine(F("| R_ref（全 AI、WI 固定 1.0、各年 R 中位数） | 0.942* | **{0:F4}**（各年 {1}） | {2} | 当前配置 wi_ref {3} |", rC, string.Join(" ", byYear.Select(v => F("{0:F3}", v))),
                x.PyCur != null && !double.IsNaN(x.PyCur.RRef) ? F("{0:F4}", x.PyCur.RRef) : "n/a", x.WiRef));
            foreach (var key in new[] { ("XV2 / CD", "player seed-years"), ("XV2", "champion seed-years"), ("LV7c", "AI poach offers") })
            {
                var r = Find(key.Item1, key.Item2);
                sb.AppendLine(F("| {0}（每队 2 次报价） | fixG（1 次）：{1} | {2} **{3}** | {4} | |", key.Item1, Py(x.PyFixG, key.Item1, key.Item2), Esc(r.Measured), r.Verdict, Py(x.PyCur, key.Item1, key.Item2)));
            }
            var tv1 = Find("TV1", "league players"); var tv2 = Find("TV2", "scouted");
            sb.AppendLine(F("| TV1（8 名青训） | fixG（7 名）：{0} | {1} **{2}** | {3} | |", Py(x.PyFixG, "TV1", "league players"), Esc(tv1.Measured), tv1.Verdict, Py(x.PyCur, "TV1", "league players")));
            sb.AppendLine(F("| TV2（选拔 t_max 0.10） | fixG（0.05）：{0} | {1} **{2}** | {3} | |", Py(x.PyFixG, "TV2", "scouted"), Esc(tv2.Measured), tv2.Verdict, Py(x.PyCur, "TV2", "scouted")));
            sb.AppendLine();
            sb.AppendLine("GV5 绝活 ΔG（s 0.22；完整示例 A 入侵、B 发育；Δeq = 对均衡胜率的影响）：");
            sb.AppendLine();
            sb.AppendLine("| 绝活 | ΔG（s 0.22） | 范围 0.6–0.9 | Δeq p | ΔG（s 0.25 对照） |");
            sb.AppendLine("|---|---|---|---|---|");
            for (int i = 0; i < mo.Gv5.Count; i++)
            {
                var g = mo.Gv5[i];
                sb.AppendLine(F("| {0} | {1:F3} | {2} | {3:+0.0000;-0.0000} | {4} |", g.Id, g.DG, g.DG >= 0.6 - 1e-9 && g.DG <= 0.9 + 1e-9 ? "PASS" : "FAIL", g.DEq, mp != null ? F("{0:F3}", mp.Gv5[i].DG) : "n/a"));
            }
            sb.AppendLine();

            // ---- new rules (2026-10-30)
            AppendNewRules(sb, x, rows);
            // ---- extras
            AppendExtras(sb, x);

            // ---- parity
            if (x.Parity != null && x.PyFixG != null)
            {
                sb.AppendLine("## 6. 移植校验：C#（fixG 旋钮）对 Python fixG");
                sb.AppendLine();
                sb.AppendLine("C# 用 fixG 的可配置旋钮重跑（s 0.25、κ_s 0.03、每队 1 次挖角、7 名青训、选拔 t_max 0.05），与 Python fixG 比较每行的第一个数。容差（本任务定义）：冠军率 ±4 个百分点、平均名次 ±0.25，其余各行见“容差”列（约为 120 种子下的抽样波动的 2～3 倍）。仍不一致的行由代码层面的差异解释（见第 8 节）。");
                sb.AppendLine();
                var prow = SimMetrics.Analyze(x.Parity, x.ScoutCost);
                var pbots = SimMetrics.BotTable(x.Parity, SimBot.All);
                sb.AppendLine("| bot | C# 对照 冠军率 | Py fixG | Δ | C# 对照 名次 | Py fixG | Δ | 一致 |");
                sb.AppendLine("|---|---|---|---|---|---|---|---|");
                int okBots = 0;
                foreach (var b in pbots)
                {
                    if (!x.PyFixG.Bots.TryGetValue(b.Bot, out var pf)) continue;
                    bool ok = Math.Abs(b.Title - pf[0]) <= 4 && Math.Abs(b.Rank - pf[4]) <= 0.25;
                    if (ok) okBots++;
                    sb.AppendLine(F("| {0} | {1:F1} | {2:F1} | {3:+0.0;-0.0} | {4:F2} | {5:F2} | {6:+0.00;-0.00} | {7} |", b.Bot, b.Title, pf[0], b.Title - pf[0], b.Rank, pf[4], b.Rank - pf[4], ok ? "是" : "**否**"));
                }
                sb.AppendLine();
                sb.AppendLine("| id | 项目 | C# 对照 | Py fixG | Δ（第一个数） | 容差 | 一致 |");
                sb.AppendLine("|---|---|---|---|---|---|---|");
                int okRows = 0, nRows = 0;
                for (int i = 0; i < prow.Count; i++)
                {
                    var r = prow[i]; var pf = x.PyFixG.Row(i, r.Id);
                    if (pf == null) continue;
                    double pv = FirstNumber(pf[2]), cv = FirstNumber(r.Measured);
                    double tol = Tolerance.TryGetValue(r.Id, out double t) ? t : double.NaN;
                    bool ok = !double.IsNaN(pv) && !double.IsNaN(cv) && Math.Abs(cv - pv) <= tol;
                    nRows++; if (ok) okRows++;
                    sb.AppendLine(F("| {0} | {1} | {2} | {3} | {4:+0.###;-0.###} | {5} | {6} |", r.Id, Esc(r.Item), Esc(r.Measured), Esc(pf[2]), cv - pv, tol, ok ? "是" : "**否**"));
                }
                sb.AppendLine();
                sb.AppendLine(F("一致：机器人 {0}/{1}，指标行 {2}/{3}。", okBots, pbots.Count, okRows, nRows));
                sb.AppendLine();
            }

            // ---- diagnostics
            sb.AppendLine("## 7. 诊断（全 AI 联赛，发布配置）");
            sb.AppendLine();
            foreach (var l in SimMetrics.Diagnostics(R)) sb.AppendLine("- " + l);
            sb.AppendLine();
            return sb.ToString();
        }

        private static void AppendNewRules(StringBuilder sb, SimReportInput x, List<MetricRow> rows)
        {
            var R = x.Shipped;
            var runs = R.SelectMany(r => r.Runs.Values).ToList();
            sb.AppendLine("## 4b. 新规则（2026-10-30）：媒体邀约、财务危机与解雇、流拍自动出售");
            sb.AppendLine();
            // LV3 under media
            var l3a = rows.First(r => r.Id == "LV3a / CD"); var l3b = rows.First(r => r.Id == "LV3b");
            var champNext = new List<double>();
            foreach (var r in R) for (int i = 0; i + 1 < r.AllAi.Count; i++) { int ch = r.AllAi[i].Champ; champNext.Add(r.AllAi[i + 1].Clubs.First(c => c.Id == ch).Fin); }
            sb.AppendLine(F("**连冠（LV3，媒体邀约取代冠军疲劳）**：同一固定策略连续两年夺冠（最差机器人）{0} **{1}**；全 AI 联赛卫冕率 {2} **{3}**（Py fixG 冠军疲劳下 14.5%）。全 AI 卫冕冠军次年平均名次 {4:F2}，进前四 {5:F0}%。",
                Esc(l3a.Measured), l3a.Verdict, l3b.Measured, l3b.Verdict, Mean(champNext), Pct(champNext.Select(v => v <= 4))));
            sb.AppendLine();
            // media per club-year
            var ai = R.SelectMany(r => r.AllAi).SelectMany(y => y.Clubs).ToList();
            string Media(IEnumerable<ClubYearStats> cs)
            {
                var l = cs.ToList();
                double off = l.Sum(c => (double)c.MediaOffered), acc = l.Sum(c => (double)c.MediaAccepted);
                return F("{0} | {1:F2} | {2:F2} | {3:F2} | {4:F0}% | {5:F1} 万 | {6:F1}", l.Count, off / Math.Max(1, l.Count), acc / Math.Max(1, l.Count), (off - acc) / Math.Max(1, l.Count),
                    100 * acc / Math.Max(1, off), l.Sum(c => (double)c.MediaIncome) / Math.Max(1, l.Count) / 1e4, l.Count > 0 ? l.Average(c => c.Stress) : double.NaN);
            }
            sb.AppendLine("**媒体邀约（每个俱乐部年）**：");
            sb.AppendLine();
            sb.AppendLine("| 样本 | 俱乐部年 | 邀约 | 接受 | 拒绝 | 接受率 | 邀约收入 | 首发平均压力 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            sb.AppendLine("| 全 AI：卫冕冠军 | " + Media(ai.Where(c => c.Defending)) + " |");
            sb.AppendLine("| 全 AI：其他俱乐部 | " + Media(ai.Where(c => !c.Defending)) + " |");
            var py = runs.SelectMany(run => run.Years.Where(y => y != null).Select(y => (run.Bot, Y: y))).ToList();
            string PMedia(IEnumerable<PlayerYear> ys)
            {
                var l = ys.ToList();
                double off = l.Sum(y => (double)y.MediaOffered), acc = l.Sum(y => (double)y.MediaAccepted);
                return F("{0} | {1:F2} | {2:F2} | {3:F2} | {4:F0}% | {5:F1} 万 | {6:F1}", l.Count, off / Math.Max(1, l.Count), acc / Math.Max(1, l.Count), (off - acc) / Math.Max(1, l.Count),
                    100 * acc / Math.Max(1, off), l.Sum(y => (double)y.MediaIncome) / Math.Max(1, l.Count) / 1e4, l.Count > 0 ? l.Average(y => y.Stress) : double.NaN);
            }
            sb.AppendLine("| 玩家机器人（合理 13 个）：卫冕年 | " + PMedia(py.Where(t => SimMetrics.Sens.Contains(t.Bot) && t.Y.Defending).Select(t => t.Y)) + " |");
            sb.AppendLine("| 玩家机器人（合理 13 个）：其他年 | " + PMedia(py.Where(t => SimMetrics.Sens.Contains(t.Bot) && !t.Y.Defending).Select(t => t.Y)) + " |");
            sb.AppendLine("| business（全接） | " + PMedia(py.Where(t => t.Bot == "business").Select(t => t.Y)) + " |");
            sb.AppendLine("| idle（全不回应 = 拒绝） | " + PMedia(py.Where(t => t.Bot == "idle").Select(t => t.Y)) + " |");
            sb.AppendLine();
            // firing per bot x offer
            sb.AppendLine("**被解雇率**（财务危机宽限 2 段用完；目标：合理机器人 < 10%）：");
            sb.AppendLine();
            sb.AppendLine("| bot | 2 年内（合并） | 3 年内（合并） | 强 | 中 | 弱 | 每次运行的危机次数 | 危机化解 % | 自救卖人 / 运行 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            foreach (var b in SimBot.All)
            {
                var br = runs.Where(r => r.Bot == b).ToList();
                if (br.Count == 0) continue;
                string Of(OfferTier o) => F("{0:F1}%", Pct(br.Where(r => r.Offer == o).Select(r => r.FiredYear > 0)));
                int starts = br.Sum(r => r.CrisisStarts), resolved = br.Sum(r => r.CrisisResolved);
                sb.AppendLine(F("| {0} | {1:F1}% | {2:F1}% | {3} | {4} | {5} | {6:F2} | {7} | {8:F2} |", b, Pct(br.Select(r => r.FiredYear > 0 && r.FiredYear <= 2)), Pct(br.Select(r => r.FiredYear > 0)),
                    Of(OfferTier.Strong), Of(OfferTier.Mid), Of(OfferTier.Weak), starts / (double)br.Count, starts > 0 ? F("{0:F0}%", 100.0 * resolved / starts) : "—", br.Average(r => (double)r.FireSales)));
            }
            var sens = runs.Where(r => SimMetrics.Sens.Contains(r.Bot)).ToList();
            sb.AppendLine();
            sb.AppendLine(F("合理机器人合计：2 年内被解雇 {0:F1}%，3 年内 {1:F1}%（按聘书 强 {2:F1}% / 中 {3:F1}% / 弱 {4:F1}%）。",
                Pct(sens.Select(r => r.FiredYear > 0 && r.FiredYear <= 2)), Pct(sens.Select(r => r.FiredYear > 0)),
                Pct(sens.Where(r => r.Offer == OfferTier.Strong).Select(r => r.FiredYear > 0)), Pct(sens.Where(r => r.Offer == OfferTier.Mid).Select(r => r.FiredYear > 0)), Pct(sens.Where(r => r.Offer == OfferTier.Weak).Select(r => r.FiredYear > 0))));
            sb.AppendLine();
            // chip-ins
            int cs = runs.Sum(r => r.CrisisSegments), ci = runs.Sum(r => r.ChipIns), st = runs.Sum(r => r.CrisisStarts), rs = runs.Sum(r => r.CrisisResolved);
            long ca = runs.Sum(r => r.ChipInAmount);
            int withChip = runs.Count(r => r.ChipIns > 0);
            sb.AppendLine(F("**财务危机与队员自掏腰包**（全部 16 个机器人 × 3 份聘书 × {0} 个种子 = {1} 次运行）：危机 {2} 次（{3:F1}% 的运行至少一次），化解 {4} 次（{5:F0}%）；危机赛段 {6} 个；自掏腰包 {7} 次（每个危机赛段 {8:F2} 次；{9} 次运行出现过），平均每次 {10:F1} 万，合计 {11:F0} 万。",
                R.Count, runs.Count, st, Pct(runs.Select(r => r.CrisisStarts > 0)), rs, st > 0 ? 100.0 * rs / st : double.NaN, cs, ci, ci / (double)Math.Max(1, cs), withChip, ci > 0 ? ca / (double)ci / 1e4 : 0, ca / 1e4));
            sb.AppendLine();
            // auto-sales
            var xl = R.SelectMany(r => r.AllAi).Select(y => y.Window).ToList();
            var pyw = py.Where(t => t.Y.ManagedWindow).Select(t => t.Y).ToList();
            sb.AppendLine(F("**挂牌流拍自动卖给联赛**（transfer.md 6）：全 AI 联赛每个转会期 {0:F2} 人（因名单 / 末位主分路保护留队 {1:F2} 人），平均价 {2:F1} 万；挂牌 {3:F2} 件 / 期，其中流拍 {4:F0}%。玩家机器人每个转会期 {5:F2} 人。",
                xl.Average(w => (double)w.UnsoldSales), xl.Average(w => (double)w.UnsoldKept), xl.Sum(w => w.UnsoldSalesValue) / Math.Max(1, xl.Sum(w => w.UnsoldSales)) / 1e4,
                xl.Average(w => (double)w.LotsListed), 100.0 * xl.Sum(w => w.LotsListed - w.SoldListed) / Math.Max(1, xl.Sum(w => w.LotsListed)), pyw.Count > 0 ? pyw.Average(y => (double)y.UnsoldSold) : 0));
            sb.AppendLine();
        }

        private static void AppendExtras(StringBuilder sb, SimReportInput x)
        {
            var R = x.Shipped;
            sb.AppendLine("## 5. 额外测量");
            sb.AppendLine();
            // 5.1 star label
            int ly = R.Sum(r => r.Extras.LabelYears), sl = R.Sum(r => r.Extras.StarLabels);
            int ly0 = R.Sum(r => r.Extras.LabelYearsY0), sl0 = R.Sum(r => r.Extras.StarLabelsY0);
            var leads = R.SelectMany(r => r.Extras.StarLeads.Select(v => (double)v)).ToList();
            sb.AppendLine(F("**5.1 “明星”标签占比**（联赛风格标签，明星路领先 ≥ {0}；年末，全 AI 联赛）：第 1–5 年 {1:F1}%（{2}/{3} 个俱乐部年），预热年 {4:F1}%。", x.StarLabelLead, 100.0 * sl / Math.Max(1, ly), sl, ly, 100.0 * sl0 / Math.Max(1, ly0)));
            sb.AppendLine();
            sb.AppendLine(F("明星路领先（= 某路主分路首发评分 − 各队该路首发中位数，取最大一路）分位数：p25 {0:F1}、p50 {1:F1}、p75 {2:F1}、p90 {3:F1}。不同门槛下的“明星”占比：{4}",
                Q(leads, .25), Q(leads, .5), Q(leads, .75), Q(leads, .9),
                string.Join("，", new[] { 8.0, 12, 15, 18, 20, 25 }.Select(t => F("≥{0}：{1:F0}%", t, Pct(leads.Select(v => v >= t)))))));
            sb.AppendLine();
            // 5.2 bench mood
            long bn = R.Sum(r => r.Extras.BenchN), snn = R.Sum(r => r.Extras.StarterN);
            var bh = Enumerable.Range(0, 11).Select(i => R.Sum(r => r.Extras.BenchHist[i])).ToArray();
            var shh = Enumerable.Range(0, 11).Select(i => R.Sum(r => r.Extras.StarterHist[i])).ToArray();
            string Bin(int i) => i == 0 ? "=0" : F("{0}–{1}", (i - 1) * 10, i * 10);
            sb.AppendLine(F("**5.2 替补心情分布**（全 AI 联赛第 1–5 年，每个赛段结束时；§4.6：替补每段 −m_play 4，回归 0.05 × (50 − 心情)）：替补平均 {0:F1}（{1:N0} 个样本），首发平均 {2:F1}。",
                R.Sum(r => r.Extras.BenchSum) / Math.Max(1, bn), bn, R.Sum(r => r.Extras.StarterSum) / Math.Max(1, snn)));
            sb.AppendLine();
            sb.AppendLine("| 心情 | " + string.Join(" | ", Enumerable.Range(0, 11).Select(Bin)) + " |");
            sb.AppendLine("|---|" + string.Concat(Enumerable.Repeat("---|", 11)));
            sb.AppendLine("| 替补 % | " + string.Join(" | ", bh.Select(v => F("{0:F1}", 100.0 * v / Math.Max(1, bn)))) + " |");
            sb.AppendLine("| 首发 % | " + string.Join(" | ", shh.Select(v => F("{0:F1}", 100.0 * v / Math.Max(1, snn)))) + " |");
            sb.AppendLine();
            var names = new[] { "1–2 段", "3–5 段", "6–11 段", "12 段以上" };
            sb.AppendLine("连续坐替补的赛段数与平均心情：" + string.Join("，", Enumerable.Range(0, 4).Select(i =>
            {
                double s = R.Sum(r => r.Extras.StreakSum[i]); long n = R.Sum(r => r.Extras.StreakN[i]);
                return F("{0} {1:F1}（{2:N0}）", names[i], s / Math.Max(1, n), n);
            })));
            sb.AppendLine();
            // 5.3 renegotiation ratios
            sb.AppendLine("**5.3 第一个转会期的重谈要价比**（market / current，市场年薪 ÷ 现年薪；只有 ≥ 1.2 的人会提出重谈）：");
            sb.AppendLine();
            var warm = R.SelectMany(r => r.Y0.Window.Reneg).ToList();
            var y1 = R.SelectMany(r => r.AllAi.Count > 0 ? r.AllAi[0].Window.Reneg : new List<RenegSample>()).ToList();
            var mine = R.SelectMany(r => r.Runs.Values.Where(run => run.Years.Count > 0 && run.Years[0] != null && run.Years[0].Xlog != null)
                .SelectMany(run => run.Years[0].Xlog.Reneg.Where(q => q.Club == run.ClubId))).ToList();
            int mineRuns = R.Sum(r => r.Runs.Values.Count(run => run.Years.Count > 0 && run.Years[0] != null));
            sb.AppendLine("| 样本 | 次数 | 每队 / 每次 | p10 | p25 | p50 | p75 | p90 | 最大 | ≥ 2× | ≥ 3× | 同意 % |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            void Line(string name, List<RenegSample> s, double per)
            {
                var v = s.Select(q => q.Ratio).ToList();
                if (v.Count == 0) { sb.AppendLine("| " + name + " | 0 | | | | | | | | | | |"); return; }
                sb.AppendLine(F("| {0} | {1} | {2:F2} | {3:F2} | {4:F2} | {5:F2} | {6:F2} | {7:F2} | {8:F2} | {9:F1}% | {10:F1}% | {11:F0}% |", name, v.Count, v.Count / per,
                    Q(v, .1), Q(v, .25), Q(v, .5), Q(v, .75), Q(v, .9), v.Max(), Pct(v.Select(t => t >= 2)), Pct(v.Select(t => t >= 3)), Pct(s.Select(q => q.Agreed))));
            }
            Line("预热年转会期（全联赛）", warm, R.Count * 8.0);
            Line("第 1 年转会期（全 AI 联赛）", y1, R.Count * 8.0);
            Line("玩家俱乐部第一个转会期（全部机器人 × 聘书）", mine, Math.Max(1, mineRuns));
            sb.AppendLine();
            var all = warm.Concat(y1).Where(q => !double.IsNaN(q.Gap0)).ToList();
            if (all.Count > 0)
            {
                double lr = all.Average(q => Math.Log(q.Ratio));
                sb.AppendLine(F("分解（预热年 + 第 1 年，{0} 个有年初快照的请求；market/current = 年初差距 × 基础年薪变化 × 荣誉/绝活加成变化 × WI 变化）：中位数 年初差距 {1:F2}、基础 {2:F2}、加成 {3:F2}、WI {4:F2}；对 log 比值的平均贡献 年初差距 {5:F0}% / 基础 {6:F0}% / 加成 {7:F0}% / WI {8:F0}%。",
                    all.Count, Median(all.Select(q => q.Gap0)), Median(all.Select(q => q.BaseF)), Median(all.Select(q => q.BonusF)), Median(all.Select(q => q.WiF)),
                    100 * all.Average(q => Math.Log(q.Gap0)) / lr, 100 * all.Average(q => Math.Log(q.BaseF)) / lr, 100 * all.Average(q => Math.Log(q.BonusF)) / lr, 100 * all.Average(q => Math.Log(q.WiF)) / lr));
                sb.AppendLine();
                sb.AppendLine("按荣誉分组的中位要价比（预热年 + 第 1 年）：" + string.Join("，", new[] { (0f, 1f, "荣誉 0"), (1f, 61f, "30–60"), (61f, 81f, "70–80"), (81f, 101f, "100") }.Select(g =>
                {
                    var s = warm.Concat(y1).Where(q => q.Honor >= g.Item1 && q.Honor < g.Item2).Select(q => q.Ratio).ToList();
                    return F("{0}：{1:F2}（{2}）", g.Item3, s.Count > 0 ? Median(s) : double.NaN, s.Count);
                })) + "；有绝活的请求中位 " + F("{0:F2}", Median(warm.Concat(y1).Where(q => q.Specs > 0).Select(q => q.Ratio))) + "。");
                sb.AppendLine();
            }
        }

        private static string Esc(string s) => (s ?? "").Replace("|", "\\|");
    }
}
