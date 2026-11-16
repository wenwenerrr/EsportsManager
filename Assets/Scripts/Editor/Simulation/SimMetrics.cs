using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using EsportsManager.Leagues;
using static EsportsManager.EditorTools.Simulation.SimMath;

namespace EsportsManager.EditorTools.Simulation
{
    /// <summary>One Balance Validation row (sim5 analyze5 rows: id, item, measured, target, verdict) plus a numeric value.</summary>
    public sealed class MetricRow
    {
        /// <summary>Row fields.</summary>
        public string Id, Item, Measured, Target, Verdict;
        /// <summary>The main number of the row (comparisons), NaN when none.</summary>
        public double Value = double.NaN;
        /// <summary>Creates a row.</summary>
        public MetricRow(string id, string item, string measured, string target, string verdict, double value = double.NaN)
        { Id = id; Item = item; Measured = measured; Target = target; Verdict = verdict; Value = value; }
    }

    /// <summary>Per-bot outcome line (analyze5 detail table).</summary>
    public sealed class BotLine
    {
        /// <summary>Bot id.</summary>
        public string Bot;
        /// <summary>Title % over Y1-3 (pooled offers), Y1 title % per offer (strong, mid, weak), mean finals rank, top-4 %, bankrupt by Y2 / Y3 %.</summary>
        public double Title, Rank, Top4, Bk2, Bk3; public double[] Y1 = new double[3];
    }

    /// <summary>
    /// Every Balance Validation metric of the six GDDs and the creative-director targets, computed from SimRunner results with
    /// the definitions of tools/sim/analyze5.py (ported line by line; see the comments for the analyze5 names).
    /// </summary>
    public static class SimMetrics
    {
        private static readonly OfferTier[] Offers = { OfferTier.Strong, OfferTier.Mid, OfferTier.Weak };
        /// <summary>The 7 competitive plans of the fun signal (analyze5 COMP7).</summary>
        public static readonly string[] Comp7 = { "balanced", "early", "mid", "late", "star", "counter", "greedy" };
        /// <summary>Sensible bots of the bankruptcy / poach checks (analyze5 SENS).</summary>
        public static readonly string[] Sens = { "ai", "balanced", "early", "mid", "late", "star", "counter", "greedy", "prerest", "contract", "scout", "kda", "bidup" };

        private static string F(string fmt, params object[] a) => string.Format(CultureInfo.InvariantCulture, fmt, a);
        private static string V(bool ok) => ok ? "PASS" : "FAIL";

        /// <summary>(finals rank, title) of played year yi (1-based); bankruptcy = game over (analyze5 eff).</summary>
        public static (int Rank, int Title) Eff(BotRun run, int yi)
        {
            // 2026-10-30: a firing is no longer game over -- the bot goes on at a new club; the year's place is that of the club
            // it managed at the finals (the prototype's eff ranked a bankrupt player 8th)
            var y = yi - 1 < run.Years.Count ? run.Years[yi - 1] : null;
            if (y == null) return (8, 0);
            return (y.Fin, y.Fin == 1 ? 1 : 0);
        }

        private static bool Bk(BotRun run) => run.FiredYear > 0;

        // Played year i (0-based), or null when the run is shorter or ended (bankruptcy).
        private static PlayerYear Y(BotRun run, int i) => i >= 0 && i < run.Years.Count ? run.Years[i] : null;

        /// <summary>analyze5 spearman (ranks by sort order, ties by index).</summary>
        public static double Spearman(IList<double> a, IList<double> b)
        {
            int n = a.Count;
            var ia = Enumerable.Range(0, n).OrderBy(i => a[i]).ToList();
            var ib = Enumerable.Range(0, n).OrderBy(i => b[i]).ToList();
            var ra = new int[n]; var rb = new int[n];
            for (int k = 0; k < n; k++) { ra[ia[k]] = k; rb[ib[k]] = k; }
            double d2 = 0; for (int i = 0; i < n; i++) d2 += (ra[i] - rb[i]) * (ra[i] - rb[i]);
            return 1 - 6 * d2 / (n * ((double)n * n - 1));
        }

        /// <summary>Per-bot outcomes.</summary>
        public static List<BotLine> BotTable(List<SeedResult> R, IList<string> bots)
        {
            var list = new List<BotLine>();
            foreach (var b in bots)
            {
                var line = new BotLine { Bot = b };
                var t = new List<bool>(); var rk = new List<double>(); var bk2 = new List<bool>(); var bk3 = new List<bool>();
                for (int oi = 0; oi < 3; oi++)
                {
                    var y1 = new List<bool>();
                    foreach (var r in R)
                    {
                        if (!r.Runs.TryGetValue((Offers[oi], b), out var run)) continue;
                        for (int yi = 1; yi <= 3; yi++) { var e = Eff(run, yi); t.Add(e.Title == 1); rk.Add(e.Rank); if (yi == 1) y1.Add(e.Title == 1); }
                        bk2.Add(Bk(run) && run.FiredYear <= 2); bk3.Add(Bk(run));
                    }
                    line.Y1[oi] = Pct(y1);
                }
                line.Title = Pct(t); line.Rank = Mean(rk); line.Top4 = Pct(rk.Select(x => x <= 4)); line.Bk2 = Pct(bk2); line.Bk3 = Pct(bk3);
                list.Add(line);
            }
            return list;
        }

        /// <summary>The Balance Validation rows (analyze5.analyze, same order and ids).</summary>
        public static List<MetricRow> Analyze(List<SeedResult> R, float scoutCost)
        {
            var rows = new List<MetricRow>();
            var bots = SimBot.All;
            var playBots = bots.Where(b => b != "norest").ToArray();
            IEnumerable<BotRun> RunsOf(string b) { foreach (var r in R) foreach (var o in Offers) if (r.Runs.TryGetValue((o, b), out var run)) yield return run; }
            BotRun Run(SeedResult r, OfferTier o, string b) => r.Runs[(o, b)];

            // ---- per-bot titles
            var trAll = new Dictionary<string, double>();
            foreach (var b in bots) trAll[b] = Pct(RunsOf(b).SelectMany(run => new[] { 1, 2, 3 }.Select(yi => Eff(run, yi).Title == 1)));
            string mx = playBots.Aggregate((x, y) => trAll[y] > trAll[x] ? y : x);
            var viable = playBots.Where(b => trAll[b] >= 5).ToList();
            rows.Add(new MetricRow("BV4a / CD", "max annual title rate of any bot", F("{0} {1:F1}%", mx, trAll[mx]), "<= 35%", V(trAll[mx] <= 35), trAll[mx]));
            rows.Add(new MetricRow("BV4b / CD", "bots with >= 5% titles", F("{0} ({1})", viable.Count, string.Join(",", viable)), ">= 4", V(viable.Count >= 4), viable.Count));
            double edge = trAll["prerest"] - trAll["balanced"];
            rows.Add(new MetricRow("BV4c / CD", "prerest title edge over balanced", F("{0:+0.0;-0.0} pp ({1:F1} vs {2:F1})", edge, trAll["prerest"], trAll["balanced"]), "<= +5 pp", V(edge <= 5), edge));
            // ---- LV9 per offer
            for (int oi = 0; oi < 3; oi++)
            {
                var o = Offers[oi];
                var y1 = playBots.ToDictionary(b => b, b => Pct(R.Select(r => Eff(Run(r, o, b), 1).Title == 1)));
                string bmax = playBots.Aggregate((x, y) => y1[y] > y1[x] ? y : x);
                double sensMed = Median(Sens.Select(b => y1[b]));
                if (o == OfferTier.Strong) rows.Add(new MetricRow("LV9 / CD", "strong offer: max Y1 title rate over bots", F("{0} {1:F1}% (sensible median {2:F1}%)", bmax, y1[bmax], sensMed), "<= 35%", V(y1[bmax] <= 35), y1[bmax]));
                if (o == OfferTier.Mid) rows.Add(new MetricRow("LV9 (info)", "mid offer: max Y1 title rate", F("{0} {1:F1}%", bmax, y1[bmax]), "record", "INFO", y1[bmax]));
                if (o == OfferTier.Weak) rows.Add(new MetricRow("LV9 / CD", "weak offer: best-bot Y1 title rate", F("{0} {1:F1}% (sensible median {2:F1}%)", bmax, y1[bmax], sensMed), ">= 3%", V(y1[bmax] >= 3), y1[bmax]));
            }
            // ---- EV4 bankruptcy
            var bkr = bots.ToDictionary(b => b, b => Pct(RunsOf(b).Select(run => Bk(run) && run.FiredYear <= 2)));
            var bkr3 = bots.ToDictionary(b => b, b => Pct(RunsOf(b).Select(Bk)));
            string worst = Sens.Aggregate((x, y) => bkr[y] > bkr[x] ? y : x);
            string worst3 = Sens.Aggregate((x, y) => bkr3[y] > bkr3[x] ? y : x);
            rows.Add(new MetricRow("EV4 / CD", "sensible bots fired within 2 yrs (worst; Python: bankrupt)", F("{0} {1:F1}% (by Y3 worst {2} {3:F1}%)", worst, bkr[worst], worst3, bkr3[worst3]), "< 10%", V(bkr[worst] < 10), bkr[worst]));
            // ---- fun signal
            var dead = new List<bool>(); var spread = new List<double>();
            foreach (var r in R) foreach (var o in Offers) for (int yi = 1; yi <= 3; yi++)
            {
                var ranks = Comp7.Select(b => Eff(Run(r, o, b), yi).Rank).ToList();
                int sp = ranks.Max() - ranks.Min();
                spread.Add(sp); dead.Add(sp <= 1);
            }
            rows.Add(new MetricRow("CD fun", "seed-years where the 7 competitive plans finish within one rank", F("{0:F1}% (median spread {1:F1})", Pct(dead), Q(spread, .5)), "well below 54-77%", V(Pct(dead) < 40), Pct(dead)));
            // ---- repeat champions
            var rep = new Dictionary<string, (double P, int N)>();
            foreach (var b in Sens.Concat(new[] { "idle", "business" }))
            {
                int num = 0, den = 0;
                foreach (var run in RunsOf(b)) for (int yi = 1; yi <= 2; yi++) if (Eff(run, yi).Title == 1) { den++; num += Eff(run, yi + 1).Title; }
                rep[b] = (den > 0 ? num / (double)den : double.NaN, den);
            }
            var repOk = rep.Where(kv => kv.Value.N >= 10).Select(kv => kv.Key).ToList();
            string rb = repOk.Count > 0 ? repOk.Aggregate((x, y) => rep[y].P > rep[x].P ? y : x) : "-";
            double rbP = rb == "-" ? double.NaN : rep[rb].P;
            rows.Add(new MetricRow("LV3a / CD", "same fixed strategy wins twice in a row: P(title t+1 | title t), worst bot", F("{0} {1:F0}% (n={2})", rb, 100 * rbP, rb == "-" ? 0 : rep[rb].N), "<= 30%", V(rbP <= 0.30), 100 * rbP));
            var repA = new List<bool>();
            foreach (var r in R) for (int i = 0; i + 1 < r.Champs.Count; i++) repA.Add(r.Champs[i].Club == r.Champs[i + 1].Club);
            rows.Add(new MetricRow("LV3b", "all-AI league repeat champion (same club next year)", F("{0:F1}%", Pct(repA)), "<= 35%", V(Pct(repA) <= 35), Pct(repA)));
            // ---- LV2 chemistry / mood gap (Y2, not bankrupt)
            var gaps = new Dictionary<string, (double C, double M)>();
            foreach (var b in Sens)
            {
                var cg = new List<double>(); var mg = new List<double>();
                foreach (var run in RunsOf(b)) { var y = Y(run, 1); if (Bk(run) || y == null) continue; cg.Add(y.Chem - y.AiChem); mg.Add(y.Mood - y.AiMood); }
                gaps[b] = (Mean(cg), Mean(mg));
            }
            string wc = Sens.Aggregate((x, y) => Math.Abs(gaps[y].C) > Math.Abs(gaps[x].C) ? y : x);
            string wm = Sens.Aggregate((x, y) => Math.Abs(gaps[y].M) > Math.Abs(gaps[x].M) ? y : x);
            rows.Add(new MetricRow("LV2 / CD", "Y2 player-vs-AI starters chemistry gap (worst sensible bot)", F("{0} {1:+0.0;-0.0}", wc, gaps[wc].C), "|gap| <= 10", V(Math.Abs(gaps[wc].C) <= 10), gaps[wc].C));
            rows.Add(new MetricRow("LV2", "Y2 player-vs-AI mood gap (worst sensible bot)", F("{0} {1:+0.0;-0.0}", wm, gaps[wm].M), "|gap| <= 10", V(Math.Abs(gaps[wm].M) <= 10), gaps[wm].M));
            // ---- CD cycle (full-system samples)
            var pairs = new[] { (X: 0, Y: 2, Name: "E>L"), (X: 1, Y: 0, Name: "M>E"), (X: 2, Y: 1, Name: "L>M") };
            var pv = pairs.ToDictionary(p => p.Name, p => new List<double>());
            (int K, double L) Lean(double e, double mm, double l) { double m = (e + mm + l) / 3; var d = new[] { e - m, mm - m, l - m }; int k = 0; for (int i = 1; i < 3; i++) if (d[i] > d[k]) k = i; return (k, d[k]); }
            var leans = new List<double>();
            foreach (var r in R)
                foreach (var s in r.Samples)
                {
                    var la = Lean(s.AE, s.AM, s.AL); var lb = Lean(s.BE, s.BM, s.BL);
                    leans.Add(la.L);
                    if (Math.Abs((s.AE + s.AM + s.AL) / 3 - (s.BE + s.BM + s.BL) / 3) > 1.5 || la.L < 2 || lb.L < 2) continue;
                    foreach (var p in pairs)
                    {
                        if (la.K == p.X && lb.K == p.Y) pv[p.Name].Add(s.V);
                        else if (lb.K == p.X && la.K == p.Y) pv[p.Name].Add(1 - s.V);
                    }
                }
            bool okc = pv.Values.Where(v => v.Count >= 30).All(v => v.Average() >= 0.45 && v.Average() <= 0.55);
            rows.Add(new MetricRow("CD cycle", "full-system X-lean vs Y-lean (X beats Y, |strength diff|<=1.5, lean>=2): eq p of X side",
                string.Join(" / ", pairs.Select(p => F("{0} {1:F3} (n={2})", p.Name, pv[p.Name].Count > 0 ? pv[p.Name].Average() : double.NaN, pv[p.Name].Count))),
                "0.45-0.55 each", V(okc), pv["E>L"].Count > 0 ? pv["E>L"].Average() : double.NaN));
            // ---- XV2 poaching of the player club
            (double P, int N) PoachShare(IEnumerable<string> bs, bool champsOnly)
            {
                var hit = new List<bool>();
                foreach (var b in bs) foreach (var run in RunsOf(b))
                    for (int yi = 1; yi <= 3; yi++)
                    {
                        var y = Y(run, yi - 1);
                        if (y == null) break;
                        if (!y.ManagedWindow) continue; // fired at the finals: that window's offers went to the AI-run club
                        if (champsOnly && y.Fin != 1) continue;
                        hit.Add(y.PoachRecv >= 1);
                    }
                return (Pct(hit), hit.Count);
            }
            var ps = PoachShare(Sens, false); var psc = PoachShare(Sens, true);
            rows.Add(new MetricRow("XV2 / CD", "player seed-years with >= 1 poach offer (sensible bots pooled)", F("{0:F1}% (n={1})", ps.P, ps.N), ">= 50%", V(ps.P >= 50), ps.P));
            rows.Add(new MetricRow("XV2", "champion seed-years with >= 1 poach offer", F("{0:F1}% (n={1})", psc.P, psc.N), ">= 80%", V(psc.P >= 80), psc.P));
            // ---- all-AI league dynamics
            var A = R.Select(r => r.AllAi).ToList();
            var xl = A.SelectMany(yrs => yrs.Select(y => y.Window)).ToList();
            var aiai = xl.Select(x => (double)(x.AiAiPoach + x.AiAiListed)).ToList();
            rows.Add(new MetricRow("XV3 / CD", "AI-AI deals (listed + poach) per window", F("mean {0:F2} (poach {1:F2}, listed {2:F2})", Mean(aiai), Mean(xl.Select(x => (double)x.AiAiPoach)), Mean(xl.Select(x => (double)x.AiAiListed))), ">= 3", V(Mean(aiai) >= 3), Mean(aiai)));
            double lots = xl.Sum(x => x.Lots), uns = xl.Sum(x => x.Unsold), bid = xl.Sum(x => x.LotAiBidders);
            rows.Add(new MetricRow("XV4a", "auction unsold rate (all-AI league)", F("{0:F1}% of {1:F1} lots/yr", 100 * uns / Math.Max(1, lots), lots / Math.Max(1, xl.Count)), "<= 40%", V(uns / Math.Max(1, lots) <= 0.40), 100 * uns / Math.Max(1, lots)));
            rows.Add(new MetricRow("XV4b / LV7b", "AI bidders per lot", F("{0:F2}", bid / Math.Max(1, lots)), ">= 1.5", V(bid / Math.Max(1, lots) >= 1.5), bid / Math.Max(1, lots)));
            var poo = xl.Select(x => (double)x.PoachOffers).ToList(); var poa = xl.Select(x => (double)x.PoachAccepted).ToList();
            rows.Add(new MetricRow("LV7c", "AI poach offers per year (all-AI league)", F("offers {0:F2}, accepted {1:F2}; years with >= 1 offer {2:F0}%", Mean(poo), Mean(poa), Pct(poo.Select(v => v >= 1))), ">= 1 / yr", V(Mean(poo) >= 1), Mean(poo)));
            var loans = A.SelectMany(yrs => yrs.SelectMany(y => y.Clubs.Select(c => c.Loan > 0 || c.Debt > 0))).ToList();
            rows.Add(new MetricRow("LV7a", "AI club-years with a league loan / debt", F("{0:F1}%", Pct(loans)), "<= 10%", V(Pct(loans) <= 10), Pct(loans)));
            // ---- LV8
            var rawY = R.Select(r => new[] { r.Y0 }.Concat(r.AllAi).Select(y => y.Clubs.Average(c => c.Raw)).ToList()).ToList();
            int ny = rawY.Count > 0 ? rawY[0].Count : 0;
            var trend = Enumerable.Range(0, ny).Select(i => rawY.Average(v => v[i])).ToList();
            double decShare = Pct(rawY.SelectMany(v => Enumerable.Range(0, ny - 1).Select(i => v[i + 1] < v[i])));
            bool nondec = Enumerable.Range(0, Math.Max(0, ny - 1)).All(i => trend[i + 1] >= trend[i] - 1e-9);
            rows.Add(new MetricRow("LV8a / CD", "AI starters mean R_main by year Y0..Y5 (all-AI league)", string.Join(" ", trend.Select(t => F("{0:F1}", t))) + F(" (seed-years declining {0:F0}%)", decShare), "non-decreasing", V(nondec), trend.Count > 0 ? trend[0] : double.NaN));
            var cors = new List<double>(); var corf = new List<double>();
            foreach (var r in R)
            {
                var seq = new[] { r.Y0 }.Concat(r.AllAi).ToList();
                for (int i = 0; i + 1 < seq.Count; i++)
                {
                    cors.Add(Spearman(seq[i].Clubs.Select(c => c.Power).ToList(), seq[i + 1].Clubs.Select(c => c.Power).ToList()));
                    corf.Add(Spearman(seq[i].Clubs.Select(c => -(double)c.Fin).ToList(), seq[i + 1].Clubs.Select(c => -(double)c.Fin).ToList()));
                }
            }
            rows.Add(new MetricRow("LV8b", "year-to-year rank correlation (strength / finals place)", F("{0:F2} / {1:F2}", Mean(cors), Mean(corf)), "0.3-0.7", V(Mean(cors) >= 0.3 && Mean(cors) <= 0.7), Mean(cors)));
            // ---- LV4 champion style
            var stCnt = new Dictionary<ClubStyle, int>(); var chCnt = new Dictionary<ClubStyle, int>();
            foreach (var r in R)
            {
                foreach (var y in r.AllAi) foreach (var c in y.Clubs) stCnt[c.StyleAfter] = (stCnt.TryGetValue(c.StyleAfter, out int v) ? v : 0) + 1;
                foreach (var ch in r.Champs) chCnt[ch.Style] = (chCnt.TryGetValue(ch.Style, out int v) ? v : 0) + 1;
            }
            double stTot = stCnt.Values.Sum(), chTot = Math.Max(1, chCnt.Values.Sum());
            var ratio = stCnt.Keys.ToDictionary(s => s, s => ((chCnt.TryGetValue(s, out int v) ? v : 0) / chTot) / (stCnt[s] / stTot));
            var ws = ratio.Count > 0 ? ratio.Aggregate((x, y) => y.Value > x.Value ? y : x) : default;
            rows.Add(new MetricRow("LV4", "AI champion style / style frequency (max)", F("{0} {1:F2} ({2})", StyleName(ws.Key), ws.Value, string.Join(", ", ratio.OrderBy(kv => StyleName(kv.Key)).Select(kv => F("{0} {1:F2}", StyleName(kv.Key), kv.Value)))), "<= 1.6", V(ws.Value <= 1.6), ws.Value));
            // ---- LV5
            var four = A.SelectMany(yrs => yrs.Select(y => y.Clubs.Select(c => c.StyleAfter).Distinct().Count() == 4)).ToList();
            var fourLab = A.SelectMany(yrs => yrs.Select(y => y.Clubs.Select(c => c.Label).Distinct().Count() == 4)).ToList();
            var labs = A.SelectMany(yrs => yrs.SelectMany(y => y.Clubs.Select(c => c.Label))).GroupBy(l => l).OrderByDescending(g => g.Count()).Select(g => F("{0}: {1}", g.Key == null ? "none" : StyleName(g.Key.Value), g.Count()));
            rows.Add(new MetricRow("LV5", "year-ends with all four styles present (declared style / visible label)", F("{0:F0}% / {1:F0}% (labels: {2})", Pct(four), Pct(fourLab), string.Join(", ", labs)), ">= 80%", V(Pct(four) >= 80), Pct(four)));
            // ---- LV6
            var swPer = new List<double>(); int aba = 0, nsw = 0; int years = R.Count > 0 ? R[0].AllAi.Count : 5;
            foreach (var r in R)
                foreach (var kv in r.StyleHist)
                {
                    var h = kv.Value;
                    swPer.Add(h.Count(e => e.Year >= 1) / (double)Math.Max(1, years));
                    for (int i = 0; i + 1 < h.Count; i++) { nsw++; if (h[i + 1].To == h[i].From) aba++; }
                }
            double abaShare = aba / (double)Math.Max(1, nsw);
            rows.Add(new MetricRow("LV6", "AI style switches per club-year; A->B->A share", F("{0:F2}; {1:F0}%", Mean(swPer), 100 * abaShare), "0.1-0.5; <= 10%", V(Mean(swPer) >= 0.1 && Mean(swPer) <= 0.5 && abaShare <= 0.10), Mean(swPer)));
            // ---- LV1 idle
            var idle = RunsOf("idle").ToList();
            var idleY1 = idle.Select(run => (double)Eff(run, 1).Rank).ToList();
            double idleOk = Pct(idle.Select(run => Eff(run, 1).Rank >= 6 || Bk(run)));
            double idleBk = Pct(idle.Select(run => Bk(run) && run.FiredYear <= 2));
            rows.Add(new MetricRow("LV1 (restated)", "idle: Y1 mean rank; seed-offers with Y1 rank >= 6 or fired; fired by Y2 (Python: bankrupt = rank 8)", F("{0:F2}; {1:F0}%; {2:F0}%", Mean(idleY1), idleOk, idleBk), "Y1 rank >= 6 or bankrupt", V(Mean(idleY1) >= 6), Mean(idleY1)));
            // ---- GV2
            double MeanRank3(BotRun run) => (Eff(run, 1).Rank + Eff(run, 2).Rank + Eff(run, 3).Rank) / 3.0;
            var gv2 = new Dictionary<string, double>();
            foreach (var sb in new[] { "early", "mid", "late", "star", "balanced" })
            {
                var beat = new List<bool>();
                foreach (var r in R) foreach (var o in Offers) { double a = MeanRank3(Run(r, o, sb)), z = MeanRank3(Run(r, o, "idle")); if (a != z) beat.Add(a < z); }
                gv2[sb] = Pct(beat);
            }
            var vs = new Dictionary<string, (double Better, double Worse)>();
            foreach (var sb in new[] { "early", "mid", "late", "star" })
            {
                int better = 0, worse = 0;
                foreach (var r in R) foreach (var o in Offers) { double a = MeanRank3(Run(r, o, sb)), z = MeanRank3(Run(r, o, "balanced")); if (a < z) better++; else if (a > z) worse++; }
                vs[sb] = (100.0 * better / Math.Max(1, better + worse), 100.0 * worse / Math.Max(1, better + worse));
            }
            bool ok2 = gv2.Values.All(v => v >= 70) && vs.Values.All(v => Math.Min(v.Better, v.Worse) >= 25);
            rows.Add(new MetricRow("GV2", "specialists & balanced beat idle (per seed-offer, mean rank Y1-3); specialist vs balanced each better",
                "beat idle: " + string.Join(", ", gv2.Select(kv => F("{0} {1:F0}%", kv.Key, kv.Value))) + "; vs balanced (spec better/worse): " + string.Join(", ", vs.Select(kv => F("{0} {1:F0}/{2:F0}", kv.Key, kv.Value.Better, kv.Value.Worse))),
                ">= 70%; each >= 25%", V(ok2), gv2["early"]));
            // ---- GV3
            var gb = new[] { "early", "mid", "late", "star", "greedy" }.ToDictionary(b => b, b => Mean(RunsOf(b).Where(run => Y(run, 0) != null).Select(run => (double)run.Years[0].NSpec)));
            double ns = Mean(RunsOf("balanced").Where(run => Y(run, 0) != null).Select(run => (double)run.Years[0].NSpec));
            var sig = A.Where(yrs => yrs.Count > 0).Select(yrs => yrs[0].Window.SpecSigned / (double)Math.Max(1, yrs[0].Window.NSigned)).ToList();
            var sigAll = xl.Select(x => x.SpecSigned / (double)Math.Max(1, x.NSigned)).ToList();
            double trn = xl.Sum(x => x.SpecSignedTrain) / (double)Math.Max(1, xl.Sum(x => x.SpecSigned));
            rows.Add(new MetricRow("GV3 (restated)", "specialties end Y1: early/mid/late/star/greedy (balanced record); league signed share Y1 / Y1-5; from training",
                F("{0} (bal {1:F2}); {2:F1}% / {3:F1}%; {4:F0}%", string.Join("/", gb.Values.Select(v => F("{0:F2}", v))), ns, 100 * Mean(sig), 100 * Mean(sigAll), 100 * trn),
                "each 1-3; 10-25%; >= 50%", V(gb.Values.All(v => v >= 1 && v <= 3) && Mean(sig) >= 0.10 && Mean(sig) <= 0.25 && trn >= 0.5), gb["early"]));
            // ---- GV4
            var gBal = RunsOf("balanced").Where(run => Y(run, 0) != null).Select(run => run.Years[0].PhGain).ToList();
            var gNor = RunsOf("norest").Where(run => Y(run, 0) != null).Select(run => run.Years[0].PhGain).ToList();
            var sNor = RunsOf("norest").Where(run => Y(run, 0) != null).Select(run => run.Years[0].Stress).ToList();
            var sBal = RunsOf("balanced").Where(run => Y(run, 0) != null).Select(run => run.Years[0].Stress).ToList();
            double red = 1 - Mean(gNor) / Mean(gBal);
            rows.Add(new MetricRow("GV4", "no-rest (high stress) vs resting team: Y1 roster phase-rating growth", F("norest {0:F2} vs balanced {1:F2} (-{2:F0}%); avg starter stress {3:F0} vs {4:F0}", Mean(gNor), Mean(gBal), 100 * red, Mean(sNor), Mean(sBal)), ">= 30% less", V(red >= 0.30), Mean(gNor)));
            // ---- EV1 business
            var bus = RunsOf("business").ToList();
            double busBk = Pct(bus.Select(Bk));
            double busNp = Pct(bus.SelectMany(run => run.Years.Where(y => y != null).Select(y => y.RankNp <= 2)));
            double busR2 = Pct(bus.Select(run => Eff(run, 2).Rank >= 5));
            rows.Add(new MetricRow("EV1 (restated)", "business bot: fired; non-prize income top-2 (seed-years); Y2 finals rank 5-8", F("{0:F1}%; {1:F0}%; {2:F0}%", busBk, busNp, busR2), "0; >= 80%; >= 80%", V(busBk == 0 && busNp >= 80 && busR2 >= 80), busBk));
            // ---- EV2a
            var mono = new Dictionary<string, double>();
            foreach (var b in playBots)
            {
                int hit = 0, tot = 0;
                foreach (var run in RunsOf(b))
                {
                    tot++;
                    if (Y(run, 0) == null || Y(run, 1) == null) continue;
                    var tr = run.Years[0].Trace.Concat(run.Years[1].Trace).ToList();
                    bool title = Eff(run, 1).Title == 1 || Eff(run, 2).Title == 1;
                    bool up = true; for (int i = 0; i + 1 < tr.Count; i++) if (tr[i + 1] < tr[i]) { up = false; break; }
                    if (title && tr.Count >= 24 && up) hit++;
                }
                mono[b] = 100.0 * hit / Math.Max(1, tot);
            }
            string wmn = playBots.Aggregate((x, y) => mono[y] > mono[x] ? y : x);
            rows.Add(new MetricRow("EV2a", "\"funds never fall over 24 segments AND >= 1 title\" (worst bot)", F("{0} {1:F1}%", wmn, mono[wmn]), "<= 5%", V(mono[wmn] <= 5), mono[wmn]));
            // ---- EV2b / XV1
            var wr = new List<double>();
            foreach (var r in R)
            {
                if (r.AllAi.Count < 2) continue;
                var ch1 = r.AllAi[0].Clubs.First(c => c.Fin == 1);
                var c2 = r.AllAi[1].Clubs.First(c => c.Id == ch1.Id);
                wr.Add(c2.Wages / (double)Math.Max(1, ch1.Wages));
            }
            var wrp = new List<double>();
            foreach (var b in Sens) foreach (var run in RunsOf(b))
                if (Eff(run, 1).Title == 1 && !Bk(run) && Y(run, 1) != null) wrp.Add(run.Years[1].Wages / (double)Math.Max(1, run.Years[0].Wages));
            rows.Add(new MetricRow("EV2b / XV1", "Y1 champion: Y2 wages paid / Y1 (median; all-AI league / player bots)", F("{0:F2} / {1:F2} (n={2})", Q(wr, .5), Q(wrp, .5), wrp.Count), ">= 1.20", V(Q(wr, .5) >= 1.2 && Q(wrp, .5) >= 1.2), Q(wr, .5)));
            // ---- EV3
            foreach (var b in new[] { "balanced", "ai" })
            {
                var iw = RunsOf(b).Where(run => !Bk(run) && Y(run, 1) != null).Select(run => run.Years[1].Income / (double)Math.Max(1, run.Years[1].Wages)).ToList();
                var mix = new Dictionary<string, List<double>> { ["sp"] = new List<double>(), ["live"] = new List<double>(), ["biz"] = new List<double>(), ["prize"] = new List<double>(), ["ev"] = new List<double>() };
                foreach (var run in RunsOf(b))
                {
                    var y = Y(run, 1);
                    if (y == null) continue;
                    double inc = Math.Max(1.0, y.Sp + y.Live + y.Biz + y.Prize + y.EvIn);
                    mix["sp"].Add(100 * y.Sp / inc); mix["live"].Add(100 * y.Live / inc); mix["biz"].Add(100 * y.Biz / inc); mix["prize"].Add(100 * y.Prize / inc); mix["ev"].Add(100 * y.EvIn / inc);
                }
                var tgt = new Dictionary<string, double> { ["sp"] = 40, ["live"] = 25, ["biz"] = 20, ["prize"] = 15 };
                bool okm = tgt.All(kv => Math.Abs(Mean(mix[kv.Key]) - kv.Value) <= 8);
                rows.Add(new MetricRow("EV3 (" + b + ")", "Y2 income/wages median; income mix sp/live/biz/prize/ev %",
                    F("{0:F2}; {1}", Q(iw, .5), string.Join("/", new[] { "sp", "live", "biz", "prize", "ev" }.Select(k => F("{0:F0}", Mean(mix[k]))))),
                    "0.9-1.1; 40/25/20/15 +-8", V(Q(iw, .5) >= 0.9 && Q(iw, .5) <= 1.1 && okm), Q(iw, .5)));
            }
            // ---- EV5
            var wi = A.Select(yrs => yrs.Select(y => y.WI).ToList()).ToList();
            var allWi = wi.SelectMany(v => v).ToList();
            double inr = Pct(wi.Select(v => v.All(x => x >= 0.85 && x <= 1.2)));
            rows.Add(new MetricRow("EV5", "WI over 5 years (all-AI league): min/median/max; seeds always in range", F("{0:F2}/{1:F2}/{2:F2}; {3:F0}%", allWi.Min(), Q(allWi, .5), allWi.Max(), inr), "0.85-1.2", V(inr >= 80), allWi.Min()));
            // ---- TV1
            var npl = xl.Select(x => (double)x.NPlayers).ToList(); var nfr = xl.Select(x => x.NFree).ToList();
            rows.Add(new MetricRow("TV1", "league players (signed+free) after each window, 5 yrs: min/median/max; free pool max", F("{0:F0}/{1:F0}/{2:F0}; {3}", npl.Min(), Math.Floor(Q(npl, .5)), npl.Max(), nfr.Max()), "80-95; <= 35", V(npl.Min() >= 80 && npl.Max() <= 95 && nfr.Max() <= 35), npl.Min()));
            // ---- TV2
            double sp_ = xl.Sum(x => x.ScoutPotSum) / Math.Max(1, xl.Sum(x => x.Scouted));
            double yp = xl.Sum(x => x.SoldYouthN) > 0 ? xl.Sum(x => x.SoldYouthPotSum) / xl.Sum(x => x.SoldYouthN) : double.NaN;
            var ypp = new List<double>(); var ypr2 = new List<double>();
            foreach (var r in R) foreach (var run in r.Runs.Values) foreach (var y in run.Years)
                if (y != null && y.Xlog != null && y.Xlog.SoldYouthN > 0) { ypp.Add(y.Xlog.SoldYouthPotSum / y.Xlog.SoldYouthN); ypr2.Add(y.Xlog.SoldYouthPriceSum / y.Xlog.SoldYouthN); }
            double costPrice = ypr2.Count > 0 ? scoutCost / Mean(ypr2) : double.NaN;
            rows.Add(new MetricRow("TV2", "scouted mean true pot vs auctioned youth (all-AI / all runs); scout cost / youth price",
                F("scout {0:F1} vs youth {1:F1} / {2:F1}; cost/price {3}", sp_, yp, Mean(ypp), ypr2.Count > 0 ? F("{0:F2}", costPrice) : "n/a (no sales)"),
                ">= 5 lower; <= 0.3", V(ypr2.Count > 0 && Mean(ypp) - sp_ >= 5 && costPrice <= 0.3), sp_));
            // ---- TV3
            var lpop = A.SelectMany(yrs => yrs.Select(y => y.LeaguePop)).ToList();
            rows.Add(new MetricRow("TV3", "league popularity range (record)", F("{0:F1}-{1:F1} (median {2:F1})", lpop.Min(), lpop.Max(), Q(lpop, .5)), "record", "INFO", lpop.Min()));
            return rows;
        }

        /// <summary>Style display name (analyze5 keys).</summary>
        public static string StyleName(ClubStyle s) => s == ClubStyle.Invade ? "invade" : s == ClubStyle.Teamfight ? "teamfight" : s == ClubStyle.Late ? "late" : "star";

        /// <summary>analyze5 detail lines (best bot per seed-offer, repeat-title rate by bot, chemistry / mood gaps by bot).</summary>
        public static List<string> Details(List<SeedResult> R)
        {
            var lines = new List<string>();
            var playBots = SimBot.All.Where(b => b != "norest").ToArray();
            var best = new Dictionary<string, double>();
            foreach (var r in R) foreach (var o in Offers)
            {
                var sc = playBots.ToDictionary(b => b, b => Enumerable.Range(1, 3).Sum(yi => Eff(r.Runs[(o, b)], yi).Rank - 10 * Eff(r.Runs[(o, b)], yi).Title));
                int m = sc.Values.Min();
                var win = sc.Where(kv => kv.Value == m).Select(kv => kv.Key).ToList();
                foreach (var b in win) best[b] = (best.TryGetValue(b, out double v) ? v : 0) + 1.0 / win.Count;
            }
            double tot = best.Values.Sum();
            lines.Add("Best bot per seed-offer (score = ranks - 10/title over 3 yrs, ties split): " + string.Join(", ", best.OrderByDescending(kv => kv.Value).Select(kv => F("{0} {1:F0}%", kv.Key, 100 * kv.Value / tot))));
            var parts = new List<string>();
            foreach (var b in Sens.Concat(new[] { "idle", "business" }))
            {
                int num = 0, den = 0;
                foreach (var r in R) foreach (var o in Offers) { var run = r.Runs[(o, b)]; for (int yi = 1; yi <= 2; yi++) if (Eff(run, yi).Title == 1) { den++; num += Eff(run, yi + 1).Title; } }
                if (den > 0) parts.Add(F("{0} {1:F0}% (n={2})", b, 100.0 * num / den, den));
            }
            lines.Add("Repeat-title rate by bot: " + string.Join(", ", parts));
            parts.Clear();
            foreach (var b in Sens)
            {
                var runs = R.SelectMany(r => Offers.Select(o => r.Runs[(o, b)])).Where(run => !Bk(run) && Y(run, 1) != null).ToList();
                parts.Add(F("{0} {1:+0.0;-0.0}/{2:+0.0;-0.0}", b, Mean(runs.Select(run => run.Years[1].Chem - run.Years[1].AiChem)), Mean(runs.Select(run => run.Years[1].Mood - run.Years[1].AiMood))));
            }
            lines.Add("Chem/mood gaps by bot (Y2, player - AI): " + string.Join(", ", parts));
            return lines;
        }

        /// <summary>analyze5.diag: yearly all-AI economy and window diagnostics.</summary>
        public static List<string> Diagnostics(List<SeedResult> R)
        {
            var lines = new List<string>();
            int ny = R.Count > 0 ? R[0].AllAi.Count : 0;
            for (int i = 0; i < ny; i++)
            {
                var ys = R.Select(r => r.AllAi[i]).ToList();
                var cl = ys.SelectMany(y => y.Clubs).ToList();
                lines.Add(F("Y{0}: AI income/wages median {1:F2}; funds median {2:F1} wan; roster mean {3:F2}; R_league {4:F3}; WI {5:F3}; choices auction/scout/sell/skip {6:F1}/{7:F1}/{8:F1}/{9:F1}; released {10:F1} renewed {11:F1}; fire sales {12:F1}; retired {13:F1}; reneg asked/agree {14:F1}/{15:F1}; poach offers/acc/ret {16:F2}/{17:F2}/{18:F2}; lots {19:F1} sold {20:F1}",
                    i + 1, Q(cl.Select(c => c.Income / (double)Math.Max(1, c.Wages)), .5), Q(cl.Select(c => (double)c.Funds), .5) / 1e4, cl.Average(c => c.Roster),
                    ys.Average(y => y.Window.R), ys.Average(y => y.WI), ys.Average(y => y.Window.ChoiceAuction), ys.Average(y => y.Window.ChoiceScout), ys.Average(y => y.Window.ChoiceSell), ys.Average(y => y.Window.ChoiceSkip),
                    ys.Average(y => y.Window.Released), ys.Average(y => y.Window.Renewed), ys.Average(y => y.FireSales), ys.Average(y => y.Window.Retired),
                    ys.Average(y => y.Window.RenegAsked), ys.Average(y => y.Window.RenegAgreed), ys.Average(y => y.Window.PoachOffers), ys.Average(y => y.Window.PoachAccepted), ys.Average(y => y.Window.PoachRetained),
                    ys.Average(y => y.Window.Lots), ys.Average(y => y.Window.Sold)));
            }
            var y0 = R.SelectMany(r => r.Y0.Clubs).ToList();
            lines.Add(F("Warm-up Y0: AI income/wages median {0:F2}; funds median {1:F1} wan; prize share {2:F0}%", Q(y0.Select(c => c.Income / (double)Math.Max(1, c.Wages)), .5), Q(y0.Select(c => (double)c.Funds), .5) / 1e4, 100.0 * y0.Sum(c => c.Prizes) / Math.Max(1, y0.Sum(c => c.Income))));
            if (ny > 0)
            {
                var c1 = R.SelectMany(r => r.AllAi[0].Clubs).ToList();
                double tot = c1.Sum(c => (double)(c.Sp + c.Live + c.Biz + c.Prizes));
                lines.Add(F("All-AI Y1 income mix sp/live/biz/prize: {0:F0}%/{1:F0}%/{2:F0}%/{3:F0}%", 100 * c1.Sum(c => c.Sp) / tot, 100 * c1.Sum(c => c.Live) / tot, 100 * c1.Sum(c => c.Biz) / tot, 100 * c1.Sum(c => c.Prizes) / tot));
            }
            return lines;
        }
    }
}
