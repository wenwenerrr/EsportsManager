using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EsportsManager.Events;
using EsportsManager.Players;
using EsportsManager.Segments;
using EsportsManager.Teams;
using EsportsManager.Tests.Players;
using EsportsManager.Tests.Segments;
using EsportsManager.Tests.Teams;
using NUnit.Framework;

namespace EsportsManager.Tests.Relationships
{
    /// <summary>design/gdd/relationships.md: relationship values (F1-F4), CPs, relation / trigger events and text variants (AC1-AC9).</summary>
    public class RelationshipTests
    {
        private const float Tol = 1e-3f;
        private static PlayerConfig _real;
        // Real personality table: assertive+assertive = -0.5, assertive+gentle = +0.5, the other combinations below are 0.
        private static PlayerConfig Real => _real ?? (_real = PlayerConfigLoader.FromJson(File.ReadAllText("Assets/Data/player_config.json")));

        private static RelationshipConfig Rel(int jitter = 0) => new RelationshipConfig
        {
            r0Scale = 30f, r0Jitter = jitter, dCompat = 4f, dWin = 1f, feud = -60f, bad = -20f, good = 20f, best = 60f,
        };

        private static Team NewTeam(int jitter = 0, IRandomSource rng = null)
        {
            var tc = TeamTestFactory.MakeTeamConfig();
            tc.relationship = Rel(jitter);
            return new Team(tc, Real, rng ?? new StubRandomSource(0.5f));
        }

        private static Player P(long id, string a, string b, string lane = "mid") =>
            TestConfigFactory.MakePlayer(Real, mainLane: lane, traitA: a, traitB: b, id: id);

        // H = -0.5 / +0.5 / 0 with the real table
        private static Player Hot(long id, string lane = "mid") => P(id, "assertive", "idealistic", lane);
        private static Player Soft(long id, string lane = "mid") => P(id, "gentle", "idealistic", lane);
        private static Player Plain(long id, string lane = "mid") => P(id, "earnest", "decisive", lane);
        private static Player Plain2(long id, string lane = "mid") => P(id, "clever", "optimistic", lane);

        // ------------------------------------------------------------ F1

        [Test]
        public void StartingValue_IsScaleTimesCompatibility_WithoutJitter()
        {
            var t = NewTeam();
            Player a = Hot(1), b = Hot(2), c = Soft(3);
            t.AddPlayer(a); t.AddPlayer(b); t.AddPlayer(c);
            Assert.AreEqual(-0.5f, a.CompatibilityWith(b), Tol, "fixture");
            Assert.AreEqual(-15f, t.GetRelationship(a, b), Tol);
            Assert.AreEqual(15f, t.GetRelationship(a, c), Tol);
            Assert.AreEqual(RelationTier.Neutral, t.TierOf(a, b));
        }

        [Test]
        public void StartingValue_IsStableOrderFreeInRange_AndDrawsNothing()
        {
            var rng = new ScriptedRandomSource(0.5f);
            var t = NewTeam(10, rng);
            var players = Enumerable.Range(1, 12).Select(i => (Player)Plain(i)).ToList();
            foreach (var p in players) t.AddPlayer(p);
            var seen = new HashSet<float>();
            for (int i = 0; i < players.Count; i++)
                for (int j = i + 1; j < players.Count; j++)
                {
                    float v = t.GetRelationship(players[i], players[j]);
                    Assert.AreEqual(v, t.GetRelationship(players[j], players[i]), Tol);
                    Assert.AreEqual(v, NewTeam(10).StartingRelationship(players[i], players[j]), Tol, "another team, same ids");
                    Assert.That(v, Is.InRange(-10f, 10f));
                    Assert.AreEqual(v, (float)Math.Round(v), Tol, "whole number");
                    seen.Add(v);
                }
            Assert.Greater(seen.Count, 5, "jitter varies between pairs");
            Assert.AreEqual(0, rng.Draws);
        }

        // ------------------------------------------------------------ F2, F3, F4

        [Test]
        public void Segment_StarterPairsDrift_BenchPairsStay()
        {
            var t = NewTeam();
            var lanes = TeamTestFactory.Lanes;
            var s = new Player[5];
            s[0] = Hot(1, lanes[0]); s[1] = Hot(2, lanes[1]);
            for (int i = 2; i < 5; i++) s[i] = Plain(i + 1, lanes[i]);
            for (int i = 0; i < 5; i++) { t.AddPlayer(s[i]); t.SetStarter(lanes[i], s[i]); }
            var bench1 = Hot(10); var bench2 = Hot(11);
            t.AddPlayer(bench1); t.AddPlayer(bench2);
            t.SettleSegment(TeamTestFactory.Input());
            Assert.AreEqual(-15f - 2f, t.GetRelationship(s[0], s[1]), Tol, "d_compat x H = 4 x -0.5");
            Assert.AreEqual(-15f, t.GetRelationship(bench1, bench2), Tol, "not together");
        }

        [Test]
        public void Segment_Wins_AddDWinPerWin()
        {
            var t = NewTeam();
            var lanes = TeamTestFactory.Lanes;
            var s = new Player[5];
            s[0] = Plain(1, lanes[0]); s[1] = Plain2(2, lanes[1]);
            for (int i = 2; i < 5; i++) s[i] = Plain(i + 1, lanes[i]);
            for (int i = 0; i < 5; i++) { t.AddPlayer(s[i]); t.SetStarter(lanes[i], s[i]); }
            Assert.AreEqual(0f, s[0].CompatibilityWith(s[1]), Tol, "fixture");
            t.SettleSegment(TeamTestFactory.Input(true, true, false));
            Assert.AreEqual(2f, t.GetRelationship(s[0], s[1]), Tol);
            t.AddWinFamiliarity(new List<IReadOnlyList<long>> { new List<long> { 1, 2 } });
            Assert.AreEqual(3f, t.GetRelationship(s[0], s[1]), Tol, "event series win");
        }

        [Test]
        public void AddRelationship_ClampsToHundred()
        {
            var t = NewTeam();
            Player a = Plain(1), b = Plain2(2);
            t.AddPlayer(a); t.AddPlayer(b);
            t.AddRelationship(a, b, 95f);
            t.AddRelationship(a, b, 20f);
            Assert.AreEqual(100f, t.GetRelationship(a, b), Tol);
            Assert.AreEqual(RelationTier.Best, t.TierOf(a, b));
            t.AddRelationship(a, b, -500f);
            Assert.AreEqual(-100f, t.GetRelationship(a, b), Tol);
            Assert.AreEqual(RelationTier.Feud, t.TierOf(a, b));
        }

        [Test]
        public void Tiers_UseTheConfiguredBounds()
        {
            var t = NewTeam();
            Assert.AreEqual(RelationTier.Feud, t.Tier(-60f));
            Assert.AreEqual(RelationTier.Bad, t.Tier(-59f));
            Assert.AreEqual(RelationTier.Bad, t.Tier(-20f));
            Assert.AreEqual(RelationTier.Neutral, t.Tier(-19f));
            Assert.AreEqual(RelationTier.Neutral, t.Tier(19f));
            Assert.AreEqual(RelationTier.Good, t.Tier(20f));
            Assert.AreEqual(RelationTier.Best, t.Tier(60f));
        }

        [Test]
        public void WithoutConfig_RelationshipsStayZero()
        {
            var t = new Team(TeamTestFactory.MakeTeamConfig(), Real, new StubRandomSource(0.5f));
            Player a = Hot(1), b = Hot(2);
            t.AddPlayer(a); t.AddPlayer(b);
            t.AddRelationship(a, b, 50f);
            Assert.AreEqual(0f, t.GetRelationship(a, b), Tol);
        }

        // ------------------------------------------------------------ departures and CPs

        [Test]
        public void Departure_ForgetsRelationships_AndRecordsACpSplit()
        {
            var t = NewTeam();
            Player a = Plain(1), b = Plain2(2), c = Hot(3);
            t.AddPlayer(a); t.AddPlayer(b); t.AddPlayer(c);
            t.AddRelationship(a, b, 40f);
            t.SetCp(a, b, CpKind.Sweet);
            t.RemovePlayer(b);
            Assert.AreEqual(0, t.CpCount);
            Assert.AreEqual(1, t.PendingCpSplits.Count);
            Assert.AreEqual(a.Id, t.PendingCpSplits[0].RemainingId);
            Assert.AreEqual(b.Id, t.PendingCpSplits[0].DepartedId);
            t.AddPlayer(b);
            Assert.AreEqual(t.StartingRelationship(a, b), t.GetRelationship(a, b), Tol, "bought back: starts over");
            Assert.AreEqual(CpKind.None, t.GetCp(a, b));
            t.RemovePlayer(a);
            Assert.AreEqual(0, t.PendingCpSplits.Count, "the remaining player left too");
        }

        private static EventEffectDef Fx(EffectType type, float v, EffectTarget target = EffectTarget.Subject) =>
            new EventEffectDef { type = type, target = target, min = v, max = v };

        private static EventConditionDef Cond(ConditionType type, float v = 0f) => new EventConditionDef { type = type, value = v };

        private static EventDef Ev(string id, EventKind kind, EventSubject subject, EventConditionDef[] conds, params EventEffectDef[] fx) => new EventDef
        {
            id = id, kind = kind, tone = EventTone.Bad, subject = subject, weight = 1f, chance = 1f,
            titleKey = "t." + id, textKey = "x." + id, conditions = conds, effects = fx,
        };

        private static EventConfig Cfg(params EventDef[] evs) => new EventConfig
        {
            actionEventChance = 0f, maxActionEvents = 0, goodBase = 0.6f, goodMin = 0.2f, goodMax = 0.85f, goodNeutral = 50f,
            maxTraitModifier = 0.05f, maxStateEvents = 0, stateAttemptChance = 1f, choiceEventChance = 0f, maxChoiceEvents = 0,
            maxRelationEvents = 1, relationAttemptChance = 1f, events = evs,
        };

        private static readonly EventDef Collapse = Ev("collapse", EventKind.Trigger, EventSubject.Pair,
            new[] { Cond(ConditionType.PairCpIs, 1), Cond(ConditionType.PairRelationAtMost, -0.5f) },
            Fx(EffectType.CpSet, 0f), Fx(EffectType.PlayerPopularity, -8f));
        private static readonly EventDef Reconcile = Ev("reconcile", EventKind.Trigger, EventSubject.Pair,
            new[] { Cond(ConditionType.PairCpIs, 2), Cond(ConditionType.PairRelationAtLeast, 40f) }, Fx(EffectType.CpSet, 1f));
        private static readonly EventDef Split = Ev("split", EventKind.Trigger, EventSubject.Player,
            new[] { Cond(ConditionType.CpPartnerLeft) }, Fx(EffectType.Mood, -8f));

        private static SegmentTestFactory.Fixture Fixture(EventConfig cfg)
        {
            var f = new SegmentTestFactory.Fixture();
            f.TeamCfg.relationship = Rel();
            f.Runner = new SegmentRunner(f.Cfg, f.Players, f.Team, f.Rng, new EventEngine(cfg, f.Players, new ScriptedRandomSource(0.5f)), f.Growth);
            return f;
        }

        [Test]
        public void Trigger_SweetCpBelowZero_Collapses_RivalAtForty_Reconciles()
        {
            var f = Fixture(Cfg(Collapse, Reconcile));
            Player a = f.Starters[0], b = f.Starters[1], c = f.Starters[2], d = f.Starters[3];
            f.Team.AddRelationship(a, b, -10f - f.Team.GetRelationship(a, b));
            f.Team.SetCp(a, b, CpKind.Sweet);
            f.Team.AddRelationship(c, d, 50f - f.Team.GetRelationship(c, d));
            f.Team.SetCp(c, d, CpKind.Rival);
            var sum = f.Run(new SegmentPlan());
            Assert.AreEqual(CpKind.None, f.Team.GetCp(a, b));
            Assert.AreEqual(CpKind.Sweet, f.Team.GetCp(c, d));
            Assert.AreEqual(1, sum.Events.Count(e => e.EventId == "collapse"));
            Assert.AreEqual(1, sum.Events.Count(e => e.EventId == "reconcile"));
            Assert.Less(sum.Events.Single(e => e.EventId == "collapse").Effects[1].Applied, 0f, "popularity effect applied");
            var again = f.Run(new SegmentPlan());
            Assert.AreEqual(0, again.Events.Count(e => e.EventId == "collapse" || e.EventId == "reconcile"), "fires once");
        }

        [Test]
        public void Trigger_CpSplit_FiresOnceForTheRemainingPlayer_WithTheDepartedName()
        {
            var f = Fixture(Cfg(Split));
            var bench = f.AddBench(9);
            Player a = f.Starters[0];
            f.Team.SetCp(a, bench, CpKind.Sweet);
            f.Team.RemovePlayer(bench);
            var sum = f.Run(new SegmentPlan());
            var o = sum.Events.Single(e => e.EventId == "split");
            Assert.AreEqual(a.Id, o.PlayerId);
            Assert.AreEqual(bench.Id, o.PartnerId);
            Assert.AreEqual(bench.Name, o.PartnerName);
            Assert.AreEqual(0, f.Team.PendingCpSplits.Count);
            Assert.AreEqual(0, f.Run(new SegmentPlan()).Events.Count(e => e.EventId == "split"));
        }

        [Test]
        public void RelationEvent_OwnSlot_PicksOnlyAMatchingPair_AndMovesTheRelationship()
        {
            var cold = Ev("cold", EventKind.Relation, EventSubject.Pair, new[] { Cond(ConditionType.PairRelationAtMost, -20f) },
                Fx(EffectType.Relationship, -5f));
            var f = Fixture(Cfg(cold));
            Player a = f.Starters[1], b = f.Starters[3];
            f.Team.AddRelationship(a, b, -30f - f.Team.GetRelationship(a, b));
            float before = f.Team.GetRelationship(a, b);
            var sum = f.Run(new SegmentPlan());
            var o = sum.Events.Single(e => e.EventId == "cold");
            CollectionAssert.AreEquivalent(new[] { a.Id, b.Id }, new[] { o.PlayerId.Value, o.PartnerId.Value });
            float drift = 4f * a.CompatibilityWith(b);
            Assert.AreEqual(before + drift - 5f, f.Team.GetRelationship(a, b), Tol);
            Assert.AreEqual(-5f, o.Effects[0].Applied, Tol);
        }

        [Test]
        public void Serials_AreUniquePerEngine()
        {
            var cold = Ev("cold", EventKind.Relation, EventSubject.Pair, new EventConditionDef[0], Fx(EffectType.Relationship, -1f));
            var f = Fixture(Cfg(cold, Collapse));
            var serials = new List<int>();
            for (int i = 0; i < 3; i++) serials.AddRange(f.Run(new SegmentPlan()).Events.Select(e => e.Serial));
            Assert.AreEqual(3, serials.Count);
            CollectionAssert.AllItemsAreUnique(serials);
        }

        [TestCase(EventKind.Relation, EventSubject.Player, EffectType.Mood)]
        [TestCase(EventKind.Trigger, EventSubject.Pair, EffectType.Funds)]
        public void Validate_RejectsBadRelationAndTriggerEvents(EventKind kind, EventSubject subject, EffectType fx)
        {
            var e = Ev("bad", kind, subject, new EventConditionDef[0],
                Fx(fx, -1f, fx == EffectType.Funds ? EffectTarget.Club : EffectTarget.Subject));
            Assert.Throws<InvalidOperationException>(() => Cfg(e).Validate());
        }

        [Test]
        public void ShippedConfigs_LoadWithRelationshipContent()
        {
            var cfg = EventConfigLoader.FromJson(File.ReadAllText("Assets/Data/event_config.json"), Real);
            Assert.AreEqual(1, cfg.maxRelationEvents);
            Assert.GreaterOrEqual(cfg.events.Count(e => e.kind == EventKind.Relation), 8);
            Assert.AreEqual(3, cfg.events.Count(e => e.kind == EventKind.Trigger));
            var tc = TeamConfigLoader.FromJson(File.ReadAllText("Assets/Data/team_config.json"));
            Assert.AreEqual(40f, tc.relationship.r0Scale, Tol);
            Assert.AreEqual(6f, tc.relationship.dCompat, Tol);
        }

        // ------------------------------------------------------------ text variants (3.1)

        private static EventTextTable Table(params string[] keyText)
        {
            var parts = new List<string>();
            for (int i = 0; i < keyText.Length; i += 2) parts.Add("{\"key\":\"" + keyText[i] + "\",\"text\":\"" + keyText[i + 1] + "\"}");
            return EventTextTable.FromJson("{\"texts\":[" + string.Join(",", parts) + "]}");
        }

        [Test]
        public void Pick_TraitVariantWins_ElseGenericVersionsRotate()
        {
            var t = Table("k", "base", "k.2", "alt", "k@fragile", "fragile", "k@fragile.2", "fragile2", "other", "o");
            var fragile = new[] { "fragile", "lazy" };
            var none = new[] { "lazy", "honest" };
            for (int s = 0; s < 40; s++)
            {
                StringAssert.StartsWith("k@fragile", t.Pick("k", fragile, null, s));
                StringAssert.StartsWith("k@fragile", t.Pick("k", none, fragile, s), "partner traits count for pair events");
                Assert.That(t.Pick("k", none, null, s), Is.EqualTo("k").Or.EqualTo("k.2"));
                Assert.AreEqual(t.Pick("k", none, null, s), t.Pick("k", none, null, s), "same serial, same text");
            }
            var generic = Enumerable.Range(0, 40).Select(s => t.Pick("k", none, null, s)).Distinct().ToList();
            Assert.AreEqual(2, generic.Count, "both generic versions appear");
            Assert.AreEqual("other", t.Pick("other", fragile, null, 3), "no variants");
            Assert.AreEqual("missing", t.Pick("missing", fragile, null, 3));
        }

        [Test]
        public void BadVariantKeys_FlagsUnknownTraitsAndMissingBases()
        {
            var t = Table("k", "base", "k@fragil", "typo", "gone@fragile", "orphan", "gone.2", "orphan2", "k@lazy", "ok");
            CollectionAssert.AreEquivalent(new[] { "k@fragil", "gone@fragile", "gone.2" }, t.BadVariantKeys(Real));
        }

        [Test]
        public void ShippedTexts_HaveNoBadVariants_AndEveryTraitHasSomeVoice()
        {
            var t = EventTextTable.FromJson(File.ReadAllText("Assets/Data/event_text_zh.json"));
            CollectionAssert.IsEmpty(t.BadVariantKeys(Real));
            var cfg = EventConfigLoader.FromJson(File.ReadAllText("Assets/Data/event_config.json"), Real);
            var traits = Real.personalityGroups.SelectMany(g => g.traits).Select(tr => tr.id).ToList();
            int withVariant = cfg.events.Count(e => traits.Any(tr => t.Pick(e.textKey, new[] { tr }, null, 1).Contains("@")));
            Assert.GreaterOrEqual(withVariant, 30, "events with at least one personality variant");
        }
    }
}
