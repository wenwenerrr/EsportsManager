using System;
using System.Collections.Generic;
using EsportsManager.Events;
using EsportsManager.Players;
using EsportsManager.Segments;
using EsportsManager.Session;
using EsportsManager.Teams;

namespace EsportsManager.UI
{
    /// <summary>One speech bubble of the settlement chat.</summary>
    public sealed class ChatBubble
    {
        /// <summary>Speaking player (always on the roster).</summary>
        public long SpeakerId;
        /// <summary>A reply to the bubble above (pair event answer or a relationship reaction): drawn indented.</summary>
        public bool Reply;
        /// <summary>Same speaker as the bubble above and not a reply: the avatar is not repeated.</summary>
        public bool Continuation;
        /// <summary>Spoken text with names and numbers filled in.</summary>
        public string Text;
        /// <summary>Event title shown as a tag (null for action and reaction bubbles).</summary>
        public string EventTitle;
        /// <summary>Tone of the event (tag colour); Neutral otherwise.</summary>
        public EventTone Tone = EventTone.Neutral;
        /// <summary>Number chips under the text.</summary>
        public List<EffectPhrase> Chips = new List<EffectPhrase>();
    }

    /// <summary>
    /// The settlement chat (2026-11-19 user decision): players report the segment in their own words, avatar on the left.
    /// <list type="bullet">
    /// <item>Must speak: everyone who brought money in (livestream income, an accepted deal) or took part in an event.</item>
    /// <item>May speak: the others, when something notable happened to them (specialty change, training gain, big mood or stress
    /// change) or as a relationship reaction.</item>
    /// <item>Event bubbles use the first-person line <c>talk.evt.&lt;id&gt;</c> (choices: <c>.opt&lt;k&gt;</c> first) and the partner
    /// answers with <c>.reply</c>; without a line the event text itself is used.</item>
    /// <item>Reactions (at most <see cref="MaxReactions"/> per segment, each reactor once): after good or bad news the teammate with the
    /// strongest relationship answers: friends praise / comfort, rivals snipe / gloat, CPs tease (design/gdd/relationships.md).</item>
    /// </list>
    /// Texts come from the event text table with personality variants (relationships.md 3.1). Deterministic: the choices depend
    /// only on the result, the team and a salt (year and segment). Pure: no UI elements; unit-tested.
    /// </summary>
    public static class SummaryChat
    {
        /// <summary>Most relationship reactions per segment.</summary>
        public const int MaxReactions = 2;
        private const float NotableGain = 4f, GoodGain = 5f, NotableMood = 6f, RelaxedStress = -12f, TiredStress = 8f;
        private const long GoodIncome = 15000;

        /// <summary>Builds the chat for <paramref name="r"/> (empty without a text table).</summary>
        public static List<ChatBubble> Build(GameSession s, SegmentResult r)
        {
            var list = new List<ChatBubble>();
            var table = s.EventTexts;
            if (table == null || s.Team == null) return list;
            var sum = r.Summary;
            int salt = (s.Season != null ? s.Season.Year : 0) * 100 + r.SegmentNumber;
            var ctx = new Ctx { S = s, T = table, Salt = salt };

            var business = new Dictionary<long, long>();
            foreach (var o in sum.OffersAccepted) { business.TryGetValue(o.PlayerId, out long v); business[o.PlayerId] = v + o.ClubAmount; }

            int reactions = 0;
            var reacted = new HashSet<long>();
            foreach (var ps in sum.Players)
            {
                var p = s.RosterPlayer(ps.PlayerId);
                if (p == null) continue;
                business.TryGetValue(p.Id, out long deal);
                bool money = ps.LivestreamIncome > 0 || deal > 0;
                bool notable = Notable(ps);
                int before = list.Count;
                if (money || notable) Add(list, ActionBubble(ctx, p, ps, deal));

                bool good = ps.SpecialtiesGained.Count > 0 || Gain(ps) >= GoodGain || ps.LivestreamIncome + deal >= GoodIncome;
                bool bad = ps.MoodDelta <= -NotableMood;
                foreach (var e in sum.Events)
                {
                    if (e.PlayerId != p.Id) continue;
                    Add(list, EventBubble(ctx, e, p));
                    if (e.Tone == EventTone.Good) good = true; else if (e.Tone == EventTone.Bad) bad = true;
                    var partner = e.PartnerId.HasValue ? s.RosterPlayer(e.PartnerId.Value) : null;
                    if (partner != null)
                    {
                        string reply = Line(ctx, e, ".reply");
                        if (reply != null) Add(list, new ChatBubble { SpeakerId = partner.Id, Reply = true, Text = Fill(ctx.T, reply, partner, p, ctx.Serial(partner.Id, e.Serial)) });
                    }
                }
                // reactions only answer a player who just spoke
                if (list.Count == before || reactions >= MaxReactions || !(good || bad)) continue;
                var re = Reaction(ctx, p, (good && !bad) || ps.SpecialtiesGained.Count > 0, reacted);
                if (re != null) { Add(list, re); reacted.Add(re.SpeakerId); reactions++; }
            }
            return list;
        }

        private sealed class Ctx
        {
            public GameSession S; public EventTextTable T; public int Salt;
            public int Serial(long id, int k) => unchecked(Salt * 7919 + (int)id * 31 + k);
        }

        private static void Add(List<ChatBubble> list, ChatBubble b)
        {
            if (b == null) return;
            if (!b.Reply && list.Count > 0 && list[list.Count - 1].SpeakerId == b.SpeakerId && !list[list.Count - 1].Reply) b.Continuation = true;
            list.Add(b);
        }

        /// <summary>True when the segment did something worth mentioning for a player without money or events.</summary>
        public static bool Notable(PlayerSegmentSummary ps) => ps.SpecialtiesGained.Count > 0 || ps.SpecialtiesLost.Count > 0
            || Gain(ps) >= NotableGain || Math.Abs(ps.MoodDelta) >= NotableMood || ps.StressDelta <= RelaxedStress || ps.StressDelta >= TiredStress;

        /// <summary>Sum of the dimension gains of the segment (0 without values).</summary>
        public static float Gain(PlayerSegmentSummary ps)
        {
            float t = 0f;
            if (ps.ValuesBefore != null && ps.ValuesAfter != null)
                for (int i = 0; i < ps.ValuesAfter.Length && i < ps.ValuesBefore.Length; i++) t += ps.ValuesAfter[i] - ps.ValuesBefore[i];
            return t;
        }

        // "练了 1 次团战，能力 +6.1，开播 1 场，收了 ¥10,395。心情超好！"
        private static ChatBubble ActionBubble(Ctx c, Player p, PlayerSegmentSummary ps, long deal)
        {
            var s = c.S;
            var frags = new List<string>();
            int k = 0;
            float gain = Gain(ps);
            if (ps.TrainPoints > 0)
            {
                var counts = new int[4];
                foreach (var t in ps.Training) counts[(int)t.Target]++;
                int best = 0;
                for (int i = 1; i < 4; i++) if (counts[i] > counts[best]) best = i;
                frags.Add(Frag(c, "talk.frag.train", p, k++).Replace("{n}", ps.TrainPoints.ToString())
                    .Replace("{target}", UiStrings.TargetName((EsportsManager.Growth.TrainingTarget)best)).Replace("{gain}", UiKit.Delta(gain)));
            }
            foreach (var id in ps.SpecialtiesGained) frags.Add(Frag(c, "talk.frag.specialty", p, k++).Replace("{spec}", s.SpecialtyName(id)));
            if (ps.StreamPoints > 0)
                frags.Add(Frag(c, "talk.frag.stream", p, k++).Replace("{n}", ps.StreamPoints.ToString()).Replace("{money}", UiKit.Yuan(ps.LivestreamIncome)));
            if (deal > 0) frags.Add(Frag(c, "talk.frag.business", p, k++).Replace("{money}", UiKit.Yuan(deal)));
            if (ps.RestPoints > 0) frags.Add(Frag(c, "talk.frag.rest", p, k++).Replace("{n}", ps.RestPoints.ToString()));
            if (frags.Count == 0) frags.Add(Frag(c, "talk.frag.idle", p, k++));
            string feel = Feeling(ps);
            string text = string.Join(UiStrings.TalkJoin, frags) + UiStrings.TalkEnd + (feel != null ? Frag(c, feel, p, k++) : "");

            var b = new ChatBubble { SpeakerId = p.Id, Text = text };
            if (ps.LivestreamIncome > 0) b.Chips.Add(new EffectPhrase(UiStrings.LivestreamIncome + " " + UiKit.YuanDelta(ps.LivestreamIncome), 1));
            if (deal > 0) b.Chips.Add(new EffectPhrase(UiStrings.BusinessIncome + " " + UiKit.YuanDelta(deal), 1));
            if (ps.TrainPoints > 0) b.Chips.Add(new EffectPhrase(string.Format(UiStrings.TrainDimsTotalFormat, UiKit.Delta(gain)), gain > 0.05f ? 1 : 0));
            foreach (var id in ps.SpecialtiesGained) b.Chips.Add(new EffectPhrase(string.Format(UiStrings.TalkSpecialtyChip, s.SpecialtyName(id)), 1));
            foreach (var id in ps.SpecialtiesLost) b.Chips.Add(new EffectPhrase(string.Format(UiStrings.TalkSpecialtyLostChip, s.SpecialtyName(id)), -1));
            Delta(b, UiStrings.Mood, ps.MoodDelta, false);
            Delta(b, UiStrings.Stress, ps.StressDelta, true);
            Delta(b, UiStrings.Popularity, ps.PopularityDelta, false);
            return b;
        }

        private static void Delta(ChatBubble b, string label, float v, bool highIsBad)
        {
            if (Math.Abs(v) < 0.5f) return;
            int sign = v > 0 ? 1 : -1;
            b.Chips.Add(new EffectPhrase(label + " " + EventEffectText.Signed(v), highIsBad ? -sign : sign));
        }

        private static string Feeling(PlayerSegmentSummary ps)
        {
            if (ps.MoodDelta >= NotableMood) return "talk.feel.great";
            if (ps.MoodDelta <= -5f) return "talk.feel.down";
            if (ps.StressDelta >= TiredStress) return "talk.feel.tired";
            if (ps.StressDelta <= RelaxedStress) return "talk.feel.relaxed";
            if (ps.MoodDelta >= 2f) return "talk.feel.good";
            return null;
        }

        private static ChatBubble EventBubble(Ctx c, EventOccurrence e, Player p)
        {
            var s = c.S;
            var partner = e.PartnerId.HasValue ? s.RosterPlayer(e.PartnerId.Value) : null;
            string key = Line(c, e, "");
            string text = key != null
                ? Fill(c.T, key, p, partner, c.Serial(p.Id, e.Serial), e.PartnerName)
                : Fill(c.T, e.TextKey, p, partner, e.Serial, e.PartnerName);
            var b = new ChatBubble { SpeakerId = p.Id, Text = text, EventTitle = c.T.Get(e.TitleKey), Tone = e.Tone };
            b.Chips.AddRange(EventEffectText.DescribeAll(e.Effects, true, e.PartnerId.HasValue));
            if (b.Chips.Count == 1 && b.Chips[0].Text == UiStrings.EffNone) b.Chips.Clear();
            return b;
        }

        // talk.evt.<id>[.opt<k>]<suffix>, the option-specific line first; null when the table has neither.
        private static string Line(Ctx c, EventOccurrence e, string suffix)
        {
            string baseKey = "talk.evt." + e.EventId;
            if (e.OptionTaken.HasValue && c.T.Has(baseKey + ".opt" + e.OptionTaken.Value + suffix)) return baseKey + ".opt" + e.OptionTaken.Value + suffix;
            return c.T.Has(baseKey + suffix) ? baseKey + suffix : null;
        }

        private static ChatBubble Reaction(Ctx c, Player news, bool good, HashSet<long> reacted)
        {
            var t = c.S.Team;
            Player best = null; float score = 0f; CpKind cp = CpKind.None;
            foreach (var o in t.Roster)
            {
                if (o.Id == news.Id || reacted.Contains(o.Id)) continue;
                float r = t.GetRelationship(news, o);
                var k = t.GetCp(news, o);
                if (k == CpKind.None && t.Tier(r) == RelationTier.Neutral) continue;
                float sc = Math.Abs(r) + (k != CpKind.None ? 200f : 0f);
                if (sc > score) { score = sc; best = o; cp = k; }
            }
            if (best == null) return null;
            // Not every time: about 60% of the chances, decided by the salt.
            if (Mix((uint)c.Serial(news.Id, 977)) % 100 >= 60) return null;
            string key;
            if (cp == CpKind.Sweet) key = good ? "talk.react.cp_praise" : "talk.react.cp_comfort";
            else if (cp == CpKind.Rival) key = good ? "talk.react.rival_good" : "talk.react.rival_bad";
            else if (t.GetRelationship(news, best) > 0) key = good ? "talk.react.praise" : "talk.react.comfort";
            else key = good ? "talk.react.snipe" : "talk.react.gloat";
            if (!c.T.Has(key)) return null;
            return new ChatBubble { SpeakerId = best.Id, Reply = true, Text = Fill(c.T, key, best, news, c.Serial(best.Id, 1301)) };
        }

        private static string Frag(Ctx c, string key, Player p, int k) => c.T.Get(c.T.Pick(key, p.Traits, null, c.Serial(p.Id, k)));

        private static string Fill(EventTextTable t, string key, Player who, Player partner, int serial, string partnerName = null)
        {
            string picked = t.Pick(key, who?.Traits, partner?.Traits, serial);
            return EventEffectText.Fill(t.Get(picked), who?.Name, partnerName ?? partner?.Name);
        }

        private static uint Mix(uint x)
        {
            unchecked { x ^= x >> 16; x *= 0x7feb352dU; x ^= x >> 15; x *= 0x846ca68bU; x ^= x >> 16; return x; }
        }
    }
}
