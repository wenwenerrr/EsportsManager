using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using EsportsManager.Leagues;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace EsportsManager.EditorTools.Simulation
{
    /// <summary>
    /// Entry points of the story-014 balance simulator: an Editor menu item and a batch method for
    /// <c>Unity -batchmode -quit -projectPath . -executeMethod EsportsManager.EditorTools.Simulation.SimEntry.RunBatch</c>.
    /// Batch arguments (all optional): -simSeeds N (120), -simSeedStart S (1000, the prototype's seeds), -simWorkers W,
    /// -simYears Y (3), -simLeagueYears L (5), -simParity 0|1 (1: also the fixG-parity batch), -simOut dir (production/qa/sim),
    /// -simDate yyyy-MM-dd (today), -simPy dir (tools/sim/results5, the Python TSVs), -simMain 0|1 (1: the report),
    /// -simExperiments 0|1 (1: also sim-experiments-&lt;date&gt;.md), -simRaw dir (JSON-lines export of every batch, for
    /// tools/sim/analyze5.py cross-checks). Writes sim-report-&lt;date&gt;.md. -simLong 1 runs the 12-year report instead (SimLong).
    /// </summary>
    public static class SimEntry
    {
        /// <summary>Settings of one pipeline run.</summary>
        public sealed class Settings
        {
            /// <summary>Seeds and run size.</summary>
            public int Seeds = 120, SeedStart = 1000, Workers = 0, Years = 3, LeagueYears = 5;
            /// <summary>Also run the fixG-parity batch; run the main report; run the experiments.</summary>
            public bool Parity = true, Main = true, Experiments = false;
            /// <summary>Run the 12-year report (SimLong) instead of the three-year pipeline.</summary>
            public bool Long;
            /// <summary>Directory for the raw JSON-lines export (null = none).</summary>
            public string Raw;
            /// <summary>Experiment variants (null = SimExperiments.Variants) and the file-name tag of the experiments file.</summary>
            public List<SimVariant> Variants; public string ExpTag = "";
            /// <summary>Output directory, Python TSV directory, report date.</summary>
            public string Out = "production/qa/sim", Py = "tools/sim/results5", Date = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            /// <summary>Bots (all by default).</summary>
            public List<string> Bots = new List<string>(SimBot.All);
        }

        /// <summary>Menu: the full balance report (120 seeds; a few minutes).</summary>
        [MenuItem("Tools/Simulation/Balance report (120 seeds)")]
        public static void MenuFull() => Report(new Settings(), (d, t) => EditorUtility.DisplayProgressBar("Story 014 simulator", d + " / " + t + " seeds", d / (float)t));

        /// <summary>Menu: a quick report (8 seeds, no parity batch) into Temp/.</summary>
        [MenuItem("Tools/Simulation/Quick report (8 seeds)")]
        public static void MenuQuick() => Report(new Settings { Seeds = 8, Parity = false, Out = "Temp/sim" }, null);

        /// <summary>Batch entry (-executeMethod): parses the arguments, writes the report, exits with 0 (or 1 on an error).</summary>
        public static void RunBatch()
        {
            int code = 0;
            try
            {
                var s = Parse(Environment.GetCommandLineArgs());
                if (s.Long) SimLong.Run(s);
                else Report(s, null);
            }
            catch (Exception e) { Debug.LogError("[sim] " + e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        /// <summary>Parses the -sim* arguments.</summary>
        public static Settings Parse(string[] args)
        {
            var s = new Settings();
            string Arg(string k) { int i = Array.IndexOf(args, k); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            int I(string k, int d) => int.TryParse(Arg(k), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : d;
            s.Seeds = I("-simSeeds", s.Seeds); s.SeedStart = I("-simSeedStart", s.SeedStart); s.Workers = I("-simWorkers", s.Workers);
            s.Years = I("-simYears", s.Years); s.LeagueYears = I("-simLeagueYears", s.LeagueYears); s.Parity = I("-simParity", 1) != 0;
            s.Out = Arg("-simOut") ?? s.Out; s.Py = Arg("-simPy") ?? s.Py; s.Date = Arg("-simDate") ?? s.Date; s.Raw = Arg("-simRaw");
            s.Main = I("-simMain", 1) != 0; s.Experiments = I("-simExperiments", 0) != 0; s.ExpTag = Arg("-simExpTag") ?? "";
            s.Long = I("-simLong", 0) != 0;
            var vs = Arg("-simVariants");
            if (!string.IsNullOrEmpty(vs)) s.Variants = vs.Split(',').Select(v => (SimVariant)Enum.Parse(typeof(SimVariant), v.Trim())).ToList();
            var bots = Arg("-simBots");
            if (!string.IsNullOrEmpty(bots)) s.Bots = bots.Split(',').Select(b => b.Trim()).Where(b => b.Length > 0).ToList();
            return s;
        }

        /// <summary>
        /// The whole pipeline: the shipped batch, the WI-frozen all-AI batch (R_ref), optionally the fixG-parity batch, the
        /// formula-level checks, a determinism re-run of two seeds, then the report. Returns the report path.
        /// </summary>
        public static string Report(Settings s, Action<int, int> progress)
        {
            try
            {
                var texts = SimTexts.Load();
                var seeds = Enumerable.Range(0, s.Seeds).Select(i => (long)(s.SeedStart + i)).ToList();
                if (s.Experiments)
                {
                    Debug.Log("[sim] experiments: " + seeds.Count + " seeds");
                    string md = SimExperiments.Run(texts, seeds, s.Workers, (v, r) => { if (s.Raw != null) SimExport.Write(r, Path.Combine(s.Raw, "raw-" + v + ".jsonl")); }, s.Variants);
                    Directory.CreateDirectory(s.Out);
                    string ep = Path.Combine(s.Out, "sim-experiments-" + s.Date + (s.ExpTag.Length > 0 ? "-" + s.ExpTag : "") + ".md");
                    File.WriteAllText(ep, md, new System.Text.UTF8Encoding(false));
                    Debug.Log("[sim] experiments: " + ep);
                }
                if (!s.Main) return null;
                var opt = new SimOptions { Bots = s.Bots, PlayYears = s.Years, LeagueYears = s.LeagueYears, Workers = s.Workers };
                var sw = Stopwatch.StartNew();
                Debug.Log("[sim] shipped batch: " + seeds.Count + " seeds");
                var shipped = SimRunner.RunBatch(texts, SimVariant.Shipped, seeds, opt, progress);
                double tShipped = sw.Elapsed.TotalSeconds; sw.Restart();
                var frozenOpt = new SimOptions { Bots = new List<string>(), Offers = new List<OfferTier>(), PlayYears = 0, LeagueYears = s.LeagueYears, Samples = false, Workers = s.Workers };
                var frozen = SimRunner.RunBatch(texts, SimVariant.WiFrozen, seeds, frozenOpt, progress);
                double tFrozen = sw.Elapsed.TotalSeconds; sw.Restart();
                List<SeedResult> parity = null; double tParity = 0;
                if (s.Parity)
                {
                    Debug.Log("[sim] fixG-parity batch");
                    parity = SimRunner.RunBatch(texts, SimVariant.FixGParity, seeds, opt, progress);
                    tParity = sw.Elapsed.TotalSeconds;
                }
                var cfg = SimConfigs.Parse(texts, SimVariant.Shipped);
                var mo = SimMatchOnly.Run(cfg);
                var mop = SimMatchOnly.Run(SimConfigs.Parse(texts, SimVariant.FixGParity));
                // determinism: two seeds again, single-threaded, compared with the batch (multi-threaded) results
                var check = SimRunner.RunBatch(texts, SimVariant.Shipped, seeds.Take(2).ToList(), new SimOptions { Bots = s.Bots, PlayYears = s.Years, LeagueYears = s.LeagueYears, Workers = 1 });
                bool same = check.Zip(shipped, (a, b) => a.AllAiHash == b.AllAiHash && a.Runs.All(kv => b.Runs[kv.Key].Hash == kv.Value.Hash)).All(v => v);
                string det = "决定论：种子 " + string.Join(", ", seeds.Take(2)) + " 单线程重跑与批量（多线程）结果的状态哈希" + (same ? "完全相同" : "**不同**");
                var x = new SimReportInput
                {
                    Date = s.Date, Seeds = seeds, Options = opt, Shipped = shipped, Frozen = frozen, Parity = parity, MatchOnly = mo, MatchOnlyParity = mop,
                    PyFixG = PyBatch.Load(Path.Combine(s.Py, "py_abl_fixG.tsv"), "Py fixG", Path.Combine(s.Py, "run_fixG.log")),
                    PyCur = PyBatch.Load(Path.Combine(s.Py, "py_abl_fixG_cur.tsv"), "Py 当前", Path.Combine(s.Py, "run_cur.log")),
                    ScoutCost = cfg.League.talent.scoutCost, WiRef = cfg.League.economy.wiRef, StarLabelLead = cfg.League.style.starLabelLead,
                    PoachOffers = cfg.League.transfer.poachOffersPerClub, YouthCount = cfg.League.talent.youthCount, ScoutTMax = cfg.League.talent.scoutTMax,
                    CycleS = cfg.Match.cycle.strength, KappaS = cfg.Match.effective.stressFactor,
                    SecShipped = tShipped, SecFrozen = tFrozen, SecParity = tParity, Determinism = det,
                };
                string path = SimReport.Write(x, s.Out);
                if (s.Raw != null)
                {
                    SimExport.Write(shipped, Path.Combine(s.Raw, "raw-main-Shipped.jsonl"));
                    SimExport.Write(frozen, Path.Combine(s.Raw, "raw-main-WiFrozen.jsonl"));
                    if (parity != null) SimExport.Write(parity, Path.Combine(s.Raw, "raw-main-FixGParity.jsonl"));
                }
                Debug.Log("[sim] report: " + path + " (" + det + ")");
                return path;
            }
            finally { if (progress != null) EditorUtility.ClearProgressBar(); }
        }
    }
}
