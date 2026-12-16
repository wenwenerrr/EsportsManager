using System.Collections.Generic;
using System.IO;
using System.Linq;
using EsportsManager.Avatars;
using EsportsManager.Events;
using EsportsManager.Segments;
using EsportsManager.Session;
using EsportsManager.Teams;
using EsportsManager.UI;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace EsportsManager.Tests.UI
{
    /// <summary>2026-11-19 settlement redesign: the bill (<see cref="SummaryBill"/>) and the player chat (<see cref="SummaryChat"/>).</summary>
    public class SummaryBillChatTests
    {
        private static string Data(string f) => File.ReadAllText("Assets/Data/" + f);

        private static GameSession Session(int seed)
        {
            var s = GameSession.FromJson(Data("player_config.json"), Data("team_config.json"), Data("segment_config.json"),
                Data("match_config.json"), Data("event_config.json"), Data("league_config.json"), seed);
            s.EventTexts = EventTextTable.FromJson(Data("event_text_zh.json"));
            s.SetAppearanceConfig(AppearanceConfig.FromJson(Data("appearance_config.json")));
            return s;
        }

        private static SegmentResult Fake(GameSession s, int segment = 1)
        {
            var sum = new SegmentSummary();
            foreach (var p in s.Team.Roster) sum.Players.Add(new PlayerSegmentSummary { PlayerId = p.Id });
            return new SegmentResult { SegmentNumber = segment, Summary = sum, FundsBefore = 100000, FundsAfter = 100000 };
        }

        // ------------------------------------------------------------ bill

        [Test]
        public void Bill_RealSegment_LinesAddUpToTheFundsChange()
        {
            var s = Session(DemoSeeds.EventsDemoSeed);
            s.ApplyScriptedPlan();
            var r = s.Resolve();
            var bill = SummaryBill.Build(r, s.PlayerName, (e, k) => s.EventTexts.Get(k), s.Team.Roster.Count);
            Assert.AreEqual(r.FundsAfter - r.FundsBefore, bill.Net);
            Assert.AreEqual(bill.Net, bill.IncomeTotal - bill.ExpenseTotal);
            Assert.AreEqual(bill.IncomeTotal, bill.Lines.Where(l => l.Kind == BillLineKind.Income).Sum(l => l.Amount));
            var live = bill.Lines.Single(l => l.Label == UiStrings.LivestreamIncome);
            foreach (var p in r.Summary.Players.Where(p => p.LivestreamIncome > 0)) StringAssert.Contains(s.PlayerName(p.PlayerId), live.Who);
        }

        [Test]
        public void Bill_MoneyOutsideTheSummary_GoesToAnOtherLine()
        {
            var s = Session(20261130);
            var r = Fake(s);
            r.Summary.LivestreamIncome = 5000;
            r.FundsAfter = r.FundsBefore + 5000 + 1234;
            var bill = SummaryBill.Build(r, s.PlayerName, (e, k) => k, 7);
            var other = bill.Lines.Single(l => l.Label == UiStrings.BillOther);
            Assert.AreEqual(BillLineKind.Income, other.Kind);
            Assert.AreEqual(1234, other.Amount);
            Assert.AreEqual(bill.Net, bill.IncomeTotal - bill.ExpenseTotal);
        }

        [Test]
        public void Bill_ClubEventsGetTheirOwnLineWithANote()
        {
            var s = Session(20261131);
            var r = Fake(s);
            var e = new EventOccurrence { EventId = "state_fan_meetup_loss", Kind = EventKind.State, Tone = EventTone.Bad, TitleKey = "evt.state_fan_meetup_loss.title" };
            e.Effects.Add(new EventEffectResult { Type = EffectType.Funds, Target = EffectTarget.Club, Value = -20000, Applied = -20000 });
            e.Effects.Add(new EventEffectResult { Type = EffectType.ClubPopularity, Target = EffectTarget.Club, Value = 1, Applied = 1 });
            r.Summary.Events.Add(e);
            r.Summary.EventExpenses = 20000;
            r.FundsAfter = r.FundsBefore - 20000;
            var bill = SummaryBill.Build(r, s.PlayerName, (x, k) => s.EventTexts.Get(k), 7);
            var line = bill.Lines.Single(l => l.Label == s.EventTexts.Get("evt.state_fan_meetup_loss.title"));
            Assert.AreEqual(BillLineKind.Expense, line.Kind);
            Assert.AreEqual(20000, line.Amount);
            StringAssert.Contains(UiStrings.EffClubPopularity.Substring(0, 3), line.Note);
            Assert.IsFalse(bill.Lines.Any(l => l.Label == UiStrings.BillOther));
        }

        // ------------------------------------------------------------ chat

        [Test]
        public void Chat_MoneyAndEventsMustSpeak_QuietPlayersStayQuiet_PartnerReplies()
        {
            var s = Session(20261132);
            var r = Fake(s);
            var ro = s.Team.Roster;
            var ps = r.Summary.Players;
            ps[0].StreamPoints = 1; ps[0].LivestreamIncome = 9000;
            ps[2].RestPoints = 1; ps[2].StressDelta = -20f;
            r.Summary.Events.Add(new EventOccurrence
            {
                EventId = "state_pair_quarrel", Kind = EventKind.State, Tone = EventTone.Bad, TitleKey = "evt.state_pair_quarrel.title",
                TextKey = "evt.state_pair_quarrel.text", PlayerId = ro[3].Id, PartnerId = ro[4].Id, Serial = 7,
            });
            var chat = SummaryChat.Build(s, r);
            var speakers = chat.Select(b => b.SpeakerId).ToList();
            Assert.Contains(ro[0].Id, speakers, "money");
            Assert.Contains(ro[2].Id, speakers, "notable rest");
            Assert.Contains(ro[3].Id, speakers, "event");
            Assert.IsFalse(speakers.Contains(ro[1].Id), "nothing happened");
            StringAssert.Contains("9,000", chat.First(b => b.SpeakerId == ro[0].Id).Text);
            var ev = chat.First(b => b.SpeakerId == ro[3].Id && b.EventTitle != null);
            Assert.AreEqual(s.EventTexts.Get("evt.state_pair_quarrel.title"), ev.EventTitle);
            int i = chat.IndexOf(ev);
            Assert.AreEqual(ro[4].Id, chat[i + 1].SpeakerId, "partner answers right after");
            Assert.IsTrue(chat[i + 1].Reply);
            foreach (var b in chat) StringAssert.DoesNotContain("{", b.Text, "placeholders filled");
        }

        [Test]
        public void Chat_CpPartnerReactsToGoodNews_AtMostTwoReactions()
        {
            var s = Session(20261133);
            var ro = s.Team.Roster;
            s.Team.SetCp(ro[0], ro[1], CpKind.Sweet);
            int found = 0;
            for (int seg = 1; seg <= 24; seg++)
            {
                var r = Fake(s, seg);
                foreach (var p in r.Summary.Players) { p.StreamPoints = 1; p.LivestreamIncome = 20000; }
                var chat = SummaryChat.Build(s, r);
                var replies = chat.Where(b => b.Reply).ToList();
                Assert.LessOrEqual(replies.Count, SummaryChat.MaxReactions);
                for (int i = 0; i < chat.Count; i++)
                    if (chat[i].Reply && chat[i].SpeakerId == ro[1].Id && chat[i - 1].SpeakerId == ro[0].Id) found++;
            }
            Assert.Greater(found, 0, "the CP partner reacts in some segments");
        }

        [Test]
        public void Chat_SameInput_SameChat()
        {
            var s = Session(20261134);
            var r = Fake(s, 5);
            foreach (var p in r.Summary.Players) { p.RestPoints = 1; p.StressDelta = -15f; p.MoodDelta = 7f; }
            var a = SummaryChat.Build(s, r).Select(b => b.Text).ToList();
            var b2 = SummaryChat.Build(s, r).Select(b => b.Text).ToList();
            CollectionAssert.AreEqual(a, b2);
        }

        [Test]
        public void TalkLines_NameRealEvents_AndEveryPairEventHasAReply()
        {
            var players = EsportsManager.Players.PlayerConfigLoader.FromJson(Data("player_config.json"));
            var cfg = EventConfigLoader.FromJson(Data("event_config.json"), players);
            var t = EventTextTable.FromJson(Data("event_text_zh.json"));
            var keys = System.Text.RegularExpressions.Regex.Matches(Data("event_text_zh.json"), "\"key\": \"(talk\\.evt\\.[^\"]+)\"")
                .Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value).ToList();
            Assert.Greater(keys.Count, 40);
            foreach (var k in keys)
            {
                string id = k.Substring("talk.evt.".Length).Split('.', '@')[0];
                Assert.IsNotNull(cfg.Find(id), k + " names an unknown event");
            }
            foreach (var e in cfg.events.Where(e => e.subject == EventSubject.Pair))
            {
                bool reply = t.Has("talk.evt." + e.id + ".reply")
                    || (e.options.Length > 0 && Enumerable.Range(0, e.options.Length).All(o => t.Has("talk.evt." + e.id + ".opt" + o + ".reply")));
                Assert.IsTrue(reply, e.id + " needs a reply line so the partner speaks");
            }
            CollectionAssert.IsEmpty(t.BadVariantKeys(players));
        }

        [Test]
        public void SummaryScreen_RendersChatBillAndStamp()
        {
            var s = Session(DemoSeeds.EventsDemoSeed);
            var root = new VisualElement();
            var ui = new GameUi(root, s, () => 0.0) { FlowGuardSeconds = 0 };
            ui.ClosePopups();
            s.ApplyScriptedPlan();
            ui.Resolve();
            Assert.IsNotNull(root.Q("summary-chat"));
            Assert.IsNotNull(root.Q("bill-net"));
            Assert.IsTrue(root.Q("stamp-profit") != null || root.Q("stamp-loss") != null);
            Assert.IsNotNull(root.Q("team-changes"));
        }
    }
}
