using System;
using System.IO;
using System.Linq;
using EsportsManager.Avatars;
using EsportsManager.Players;
using EsportsManager.Session;
using EsportsManager.Tests.Players;
using NUnit.Framework;
using Look = EsportsManager.Avatars.Appearance;

namespace EsportsManager.Tests.Appearance
{
    /// <summary>design/gdd/appearance.md acceptance criteria 1-8 (rules, generation, surgery, kit, renderer).</summary>
    public class AppearanceTests
    {
        private static string Data(string f) => File.ReadAllText("Assets/Data/" + f);
        private static AppearanceConfig Cfg() => AppearanceConfig.FromJson(Data("appearance_config.json"));
        private static AppearanceRules Rules() => new AppearanceRules(Cfg());

        private static Look Make(string face = "oval", string eyes = "dot", string brows = "flat", string mouth = "small",
            string hair = "messy", string hairColor = "black", string complexion = "normal")
        {
            var a = new Look();
            a[AppearanceSlots.Face] = face; a[AppearanceSlots.Eyes] = eyes; a[AppearanceSlots.Brows] = brows;
            a[AppearanceSlots.Mouth] = mouth; a[AppearanceSlots.Hair] = hair; a[AppearanceSlots.HairColor] = hairColor;
            a[AppearanceSlots.Complexion] = complexion; a[AppearanceSlots.Skin] = "warm"; a[AppearanceSlots.EyeColor] = "black";
            a[AppearanceSlots.Blush] = "pink";
            return a;
        }

        private static GameSession League(int seed) => GameSession.FromJson(Data("player_config.json"), Data("team_config.json"),
            Data("segment_config.json"), Data("match_config.json"), Data("event_config.json"), Data("league_config.json"), seed);

        private static GameSession LeagueWithLooks(int seed)
        {
            var s = League(seed);
            s.SetAppearanceConfig(Cfg());
            return s;
        }

        // ---- AC1: F1 range ----

        [Test]
        public void Score_EveryCombination_StaysInRangeAndSpansIt()
        {
            var r = Rules();
            var scored = r.Config.slots.Where(s => s.Scored).ToArray();
            float min = 100f, max = 0f;
            var a = Make();
            void Walk(int i)
            {
                if (i == scored.Length) { float v = r.Score(a); min = Math.Min(min, v); max = Math.Max(max, v); return; }
                foreach (var o in scored[i].options) { a[scored[i].id] = o.id; Walk(i + 1); }
            }
            Walk(0);
            Assert.That(min, Is.GreaterThanOrEqualTo(0f).And.LessThanOrEqualTo(15f));
            Assert.That(max, Is.LessThanOrEqualTo(100f).And.GreaterThanOrEqualTo(95f));
        }

        [Test]
        public void Score_GddExample_BrightEyesAddNinePointNine()
        {
            var r = Rules();
            float before = r.Score(Make(eyes: "dot"));
            float after = r.Score(Make(eyes: "bright"));
            Assert.AreEqual(9.9f, after - before, 0.01f, "eyes 55 -> 85, weight .22, b1 1.5");
        }

        [Test]
        public void Score_HarmonyRule_AddsItsDelta()
        {
            var r = Rules();
            float plain = r.Score(Make(eyes: "narrow", brows: "flat"));
            float sword = r.Score(Make(eyes: "narrow", brows: "sword"));
            // brows 65 -> 80 (x .08) plus rule "细长眼 + 剑眉" +5, both x b1 1.5
            Assert.AreEqual((15f * 0.08f + 5f) * 1.5f, sword - plain, 0.01f);
        }

        // ---- AC2 / AC3: F2 generation ----

        [Test]
        public void Generate_TargetsAcrossTheRange_HitWithinTolerance()
        {
            var r = Rules();
            int hits = 0, total = 0;
            float worst = 0f;
            foreach (float target in new[] { 30f, 45f, 60f, 75f, 90f })
                for (int id = 0; id < 50; id++)
                {
                    var a = r.Generate(target, new SeededRandomSource(id * 101 + (int)target));
                    float err = Math.Abs(r.Score(a) - target);
                    worst = Math.Max(worst, err);
                    if (err <= 1f) hits++;
                    total++;
                }
            Assert.That(hits / (float)total, Is.GreaterThanOrEqualTo(0.95f));
            Assert.That(worst, Is.LessThanOrEqualTo(3f));
        }

        [Test]
        public void AppearanceOf_SameSeed_SameLooksAndNoNumberChanges()
        {
            var s1 = LeagueWithLooks(20261117);
            var s2 = LeagueWithLooks(20261117);
            var p1 = s1.Team.Roster[0];
            var p2 = s2.Team.Roster[0];
            float looks = p1.Looks;
            var a1 = s1.AppearanceOf(p1);
            Assert.IsTrue(a1.SameAs(s2.AppearanceOf(p2)));
            Assert.AreEqual(looks, p1.Looks, "generation never changes Looks");
            Assert.AreEqual(p1.Looks, s1.Appearances.Score(a1), 3f);
        }

        // ---- AC4: quote ----

        [Test]
        public void Quote_EyesAndHairColor_IsEightPointThreeWanWithOneSurgicalLine()
        {
            var q = Rules().Quote(Make(eyes: "dot", hairColor: "black"), Make(eyes: "bright", hairColor: "flax"));
            Assert.AreEqual(83000, q.Total);
            Assert.AreEqual(2, q.Lines.Count);
            Assert.AreEqual(1, q.Lines.Count(l => l.Surgical));
            Assert.AreEqual("眼综合", q.Lines.Single(l => l.Surgical).Procedure);
        }

        [Test]
        public void Quote_SkinToneChange_Throws()
        {
            var to = Make();
            to[AppearanceSlots.Skin] = "wheat";
            Assert.Throws<ArgumentException>(() => Rules().Quote(Make(), to));
        }

        // ---- AC5: failure ----

        [Test]
        public void Perform_FailRoll_GivesALowerScoringOptionAndUpdatesLooks()
        {
            var r = Rules();
            var p = TestConfigFactory.MakePlayer(TestConfigFactory.Make());
            p.Looks = 60f;
            var from = Make(eyes: "fox");
            var res = r.Perform(p, from, Make(eyes: "bright"), new StubRandomSource(0f));
            Assert.AreEqual(new[] { AppearanceSlots.Eyes }, res.FailedSlots.ToArray());
            var slot = r.Config.GetSlot(AppearanceSlots.Eyes);
            Assert.Less(slot.Find(res.After[AppearanceSlots.Eyes]).score, slot.Find("fox").score);
            Assert.AreEqual(60f + r.Score(res.After) - r.Score(from), p.Looks, 0.001f);
            Assert.AreSame(res.After, p.Appearance);
        }

        [Test]
        public void Perform_FailOnLowestOption_KeepsIt()
        {
            var r = Rules();
            var p = TestConfigFactory.MakePlayer(TestConfigFactory.Make());
            var res = r.Perform(p, Make(eyes: "narrow"), Make(eyes: "bright"), new StubRandomSource(0f));
            Assert.AreEqual("narrow", res.After[AppearanceSlots.Eyes]);
        }

        [Test]
        public void Perform_NonSurgicalOnly_NeverFails()
        {
            var r = Rules();
            var p = TestConfigFactory.MakePlayer(TestConfigFactory.Make());
            var res = r.Perform(p, Make(hair: "bowl"), Make(hair: "side"), new StubRandomSource(0f));
            Assert.IsEmpty(res.FailedSlots);
            Assert.AreEqual("side", res.After[AppearanceSlots.Hair]);
        }

        [Test]
        public void Perform_SuccessRoll_AppliesTargetAndAddsScoreDelta()
        {
            var r = Rules();
            var p = TestConfigFactory.MakePlayer(TestConfigFactory.Make());
            p.Looks = 50f;
            var res = r.Perform(p, Make(eyes: "dot"), Make(eyes: "bright"), new StubRandomSource(1f));
            Assert.IsEmpty(res.FailedSlots);
            Assert.AreEqual(59.9f, p.Looks, 0.01f);
        }

        // ---- AC6: session rules ----

        [Test]
        public void Surgery_PaysAndChangesLooks()
        {
            var s = LeagueWithLooks(20261118);
            var p = s.Team.Roster.First(x => x.Age >= 18);
            var target = s.AppearanceOf(p).Clone();
            target[AppearanceSlots.Hair] = target[AppearanceSlots.Hair] == "side" ? "messy" : "side";
            long funds = s.Team.Funds;
            var res = s.PerformSurgery(p.Id, target, out var err);
            Assert.AreEqual(SurgeryError.None, err);
            Assert.AreEqual(5000, funds - s.Team.Funds);
            Assert.AreEqual(target[AppearanceSlots.Hair], p.Appearance[AppearanceSlots.Hair]);
            Assert.AreEqual(res.LooksAfter, p.Looks);
        }

        [Test]
        public void Surgery_Minor_BlocksSurgicalButAllowsStyling()
        {
            var s = LeagueWithLooks(20261119);
            var young = TestConfigFactory.MakePlayer(TestConfigFactory.Make(), age: 17, id: 990001);
            s.Team.AddPlayer(young);
            var eyes = s.AppearanceOf(young).Clone();
            eyes[AppearanceSlots.Eyes] = eyes[AppearanceSlots.Eyes] == "bright" ? "fox" : "bright";
            Assert.AreEqual(SurgeryError.Minor, s.CheckSurgery(young.Id, eyes, out _));
            var hair = s.AppearanceOf(young).Clone();
            hair[AppearanceSlots.Hair] = hair[AppearanceSlots.Hair] == "side" ? "messy" : "side";
            Assert.AreEqual(SurgeryError.None, s.CheckSurgery(young.Id, hair, out _));
        }

        [Test]
        public void Surgery_NotEnoughFunds_IsRefused()
        {
            var s = LeagueWithLooks(20261120);
            var p = s.Team.Roster.First(x => x.Age >= 18);
            var target = s.AppearanceOf(p).Clone();
            target[AppearanceSlots.Face] = target[AppearanceSlots.Face] == "melon" ? "oval" : "melon";
            s.Team.Funds = 149_999;
            Assert.AreEqual(SurgeryError.NotEnoughFunds, s.CheckSurgery(p.Id, target, out var q));
            Assert.AreEqual(150000, q.Total);
        }

        [Test]
        public void Surgery_NoChangeAndOtherClubsPlayer_AreRefused()
        {
            var s = LeagueWithLooks(20261121);
            var p = s.Team.Roster.First();
            Assert.AreEqual(SurgeryError.NoChange, s.CheckSurgery(p.Id, s.AppearanceOf(p).Clone(), out _));
            var other = s.World.Clubs.First(c => !c.IsPlayer).Team.Roster.First();
            Assert.AreEqual(SurgeryError.NotOwnPlayer, s.CheckSurgery(other.Id, s.AppearanceOf(other).Clone(), out _));
        }

        // ---- AC7: kit ----

        [Test]
        public void Kit_FirstDesignFree_SecondOnlyInWindowForFee()
        {
            var s = LeagueWithLooks(20261122);
            var k = s.KitOf(s.PlayerClub).Clone();
            k.Cut = k.Cut == "racing" ? "polo" : "racing";
            long funds = s.Team.Funds;
            Assert.AreEqual(0, s.KitChangeFee);
            Assert.AreEqual(KitError.None, s.ChangeKit(k));
            Assert.AreEqual(funds, s.Team.Funds);
            var k2 = k.Clone();
            k2.Pattern = k.Pattern == "solid" ? "hstripes" : "solid";
            Assert.AreEqual(20000, s.KitChangeFee);
            Assert.AreEqual(KitError.OutsideWindow, s.ChangeKit(k2));
        }

        [Test]
        public void Kit_AiClubs_GetAStableRandomKit()
        {
            var s1 = LeagueWithLooks(20261123);
            var s2 = LeagueWithLooks(20261123);
            var c1 = s1.World.Clubs.First(c => !c.IsPlayer);
            var c2 = s2.World.Clubs.First(c => c.Id == c1.Id);
            Assert.IsTrue(s1.KitOf(c1).SameAs(s2.KitOf(c2)));
            Assert.AreNotEqual(s1.KitOf(c1).Primary, s1.KitOf(c1).Secondary);
        }

        // ---- AC8: renderer ----

        [Test]
        public void Render_IsTwentyFourByTwentyNine_AndHairChangesPixels()
        {
            var cfg = Cfg();
            var rd = new AvatarRenderer(cfg);
            var a = rd.Render(Make(hair: "messy"), null);
            var b = rd.Render(Make(hair: "bowl"), null);
            Assert.AreEqual(AvatarRenderer.Width * AvatarRenderer.Height, a.Length);
            Assert.IsTrue(a.Where((c, i) => !c.Equals(b[i])).Any());
            Assert.IsTrue(a.Any(c => c.a == 0), "background stays transparent");
        }

        [Test]
        public void Render_EveryOptionAndKit_DoesNotThrow()
        {
            var cfg = Cfg();
            var rd = new AvatarRenderer(cfg);
            foreach (var slot in cfg.slots)
                foreach (var o in slot.options)
                {
                    var a = Make();
                    a[slot.id] = o.id;
                    Assert.DoesNotThrow(() => rd.Render(a, null), slot.id + ":" + o.id);
                }
            foreach (var cut in cfg.kit.cuts)
                foreach (var pat in cfg.kit.patterns)
                    Assert.DoesNotThrow(() => rd.Render(Make(), new Kit { Cut = cut.id, Pattern = pat.id, Primary = "red", Secondary = "white" }));
        }

        [Test]
        public void Config_BadWeights_FailValidation()
        {
            var cfg = Cfg();
            cfg.GetSlot(AppearanceSlots.Face).weight = 0.5f;
            Assert.Throws<InvalidOperationException>(cfg.Validate);
        }
    }
}
