using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EsportsManager.EditorTools.Simulation;
using EsportsManager.Leagues;
using NUnit.Framework;

namespace EsportsManager.Tests.Simulation
{
    /// <summary>
    /// Story 014 smoke tests: the headless simulator drives the real game code with every bot, is deterministic per seed (also
    /// across worker threads), and writes the balance report. Small runs only; the full 120-seed batch is the editor menu /
    /// -executeMethod entry (SimEntry).
    /// </summary>
    public sealed class SimulationSmokeTests
    {
        private static SimTexts _texts;
        private static SimTexts Texts => _texts ?? (_texts = SimTexts.Load());

        private static SimOptions Small(IEnumerable<string> bots, int workers, params OfferTier[] offers) => new SimOptions
        {
            Bots = bots.ToList(), Offers = offers.Length > 0 ? offers.ToList() : new List<OfferTier> { OfferTier.Mid },
            PlayYears = 1, LeagueYears = 1, Workers = workers,
        };

        [Test]
        public void EveryBot_PlaysAYear_WithoutRefusedPlansOrStuckWindows()
        {
            var r = SimRunner.RunBatch(Texts, SimVariant.Shipped, new long[] { 7 }, Small(SimBot.All, 1))[0];
            Assert.AreEqual(SimBot.All.Length, r.Runs.Count);
            Assert.IsTrue(r.WarmupsIdentical, "every bot world replays the same warm-up");
            foreach (var run in r.Runs.Values)
            {
                Assert.AreEqual(0, run.InvalidPlans, run.Bot + " plans must pass the runner's validation");
                Assert.AreEqual(0, run.WindowFallbacks, run.Bot + " must finish its transfer window");
                Assert.AreEqual(1, run.Years.Count, run.Bot);
                Assert.IsNotNull(run.Years[0], run.Bot + ": a firing no longer ends the run (the bot takes a dismissal offer)");
            }
            Assert.AreEqual(1, r.AllAi.Count);
            Assert.IsNotNull(r.AllAi[0].Window);
            Assert.Greater(r.Samples.Count, 0, "cycle samples recorded");
        }

        [Test]
        public void SameSeed_GivesIdenticalResults_AcrossRunsAndWorkerThreads()
        {
            var bots = new[] { "ai", "balanced", "greedy", "counter", "star", "idle" };
            var seeds = new long[] { 11, 12 };
            var a = SimRunner.RunBatch(Texts, SimVariant.Shipped, seeds, Small(bots, 1));
            var b = SimRunner.RunBatch(Texts, SimVariant.Shipped, seeds, Small(bots, 2));
            for (int i = 0; i < seeds.Length; i++)
            {
                Assert.AreEqual(a[i].AllAiHash, b[i].AllAiHash, "all-AI league, seed " + seeds[i]);
                CollectionAssert.AreEqual(a[i].OfferClubs, b[i].OfferClubs);
                foreach (var kv in a[i].Runs)
                {
                    var o = b[i].Runs[kv.Key];
                    Assert.AreEqual(kv.Value.Hash, o.Hash, kv.Key + " seed " + seeds[i]);
                    Assert.AreEqual(kv.Value.Years[0]?.Fin, o.Years[0]?.Fin);
                    Assert.AreEqual(kv.Value.Years[0]?.Funds, o.Years[0]?.Funds);
                }
            }
            Assert.AreNotEqual(a[0].AllAiHash, a[1].AllAiHash, "different seeds give different leagues");
        }

        [Test]
        public void Report_IsWritten_WithTheBalanceTables()
        {
            var seeds = new long[] { 21 };
            var all = new[] { OfferTier.Strong, OfferTier.Mid, OfferTier.Weak };
            var opt = Small(SimBot.All, 2, all);
            var shipped = SimRunner.RunBatch(Texts, SimVariant.Shipped, seeds, opt);
            var frozen = SimRunner.RunBatch(Texts, SimVariant.WiFrozen, seeds, new SimOptions { Bots = new List<string>(), Offers = new List<OfferTier>(), PlayYears = 0, LeagueYears = 1, Samples = false, Workers = 1 });
            var cfg = SimConfigs.Parse(Texts, SimVariant.Shipped);
            var x = new SimReportInput
            {
                Date = "smoke", Seeds = seeds, Options = opt, Shipped = shipped, Frozen = frozen, MatchOnly = SimMatchOnly.Run(cfg, 20),
                ScoutCost = cfg.League.talent.scoutCost, WiRef = cfg.League.economy.wiRef, StarLabelLead = cfg.League.style.starLabelLead,
                PoachOffers = cfg.League.transfer.poachOffersPerClub, YouthCount = cfg.League.talent.youthCount, ScoutTMax = cfg.League.talent.scoutTMax,
                CycleS = cfg.Match.cycle.strength, KappaS = cfg.Match.effective.stressFactor,
            };
            string dir = Path.Combine(Path.GetTempPath(), "sim014-smoke-" + Guid.NewGuid().ToString("N"));
            try
            {
                string path = SimReport.Write(x, dir);
                Assert.IsTrue(File.Exists(path));
                string text = File.ReadAllText(path);
                StringAssert.Contains("| BV4a / CD |", text);
                StringAssert.Contains("| TV2 |", text);
                StringAssert.Contains("| BV1 |", text);
                StringAssert.Contains("R_ref", text);
                StringAssert.Contains("5.3", text);
                var rows = SimMetrics.Analyze(shipped, cfg.League.talent.scoutCost);
                Assert.AreEqual(38, rows.Count, "every analyze5 row (same order and ids as the prototype)");
                Assert.IsTrue(rows.All(r => r.Verdict == "PASS" || r.Verdict == "FAIL" || r.Verdict == "INFO"));
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }
    }
}
