using System.Collections.Generic;
using EsportsManager.Events;
using EsportsManager.Session;
using UnityEngine;
using UnityEngine.UIElements;

namespace EsportsManager.UI
{
    /// <summary>
    /// Settlement after a segment (2026-11-19 user decision, prototypes/summary-bill): on the left the players report in speech
    /// bubbles (<see cref="SummaryChat"/>), on the right the club's bill (<see cref="SummaryBill"/>) and the team changes. All
    /// bubbles are shown at once with a short pop-in animation, played once per result.
    /// </summary>
    public static class SummaryScreen
    {
        private static readonly Color Paper = new Color32(255, 253, 246, 255);
        private const float SideWidth = 440f;
        private static SegmentResult _animated;

        /// <summary>Builds the panel into ui.Root from <see cref="GameSession.LastResult"/>.</summary>
        public static void Build(GameUi ui, VisualElement root)
        {
            var s = ui.Session;
            var r = s.LastResult;
            var sum = r.Summary;
            bool animate = !ReferenceEquals(_animated, r);
            _animated = r;
            root.style.flexDirection = FlexDirection.Column;
            root.style.backgroundColor = UiKit.Background;
            UiKit.Pad(root, 8);

            var title = UiKit.Row(44);
            title.Add(UiKit.Lbl(string.Format(UiStrings.SummaryTitleFormat, r.SegmentNumber), 22, UiKit.Text, true));
            var pts = UiKit.Lbl(string.Format(UiStrings.PointsUnusedFormat, sum.PointsUsed, sum.PointsUnused), 13, UiKit.TextDim);
            pts.style.marginLeft = 16; title.Add(pts);
            title.Add(UiKit.Spacer());
            // After an event segment the next step is the event's prep screen (numbers.md 4.18), not the next segment.
            var ev = s.EventPhase == EventPhase.Prepare ? s.CurrentEvent?.Event : null;
            var next = UiKit.Btn(ev != null ? string.Format(UiStrings.NextStepFormat, UiStrings.EventName(ev.Def.nameKey)) : UiStrings.NextSegment,
                ui.NextSegment, UiKit.Good, true, 15);
            next.name = "next-step"; ui.GuardFlowButton(next, true);
            title.Add(next);
            root.Add(title);

            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row; body.style.flexGrow = 1; body.style.flexShrink = 1; body.style.flexBasis = 0; body.style.minHeight = 0;
            root.Add(body);
            body.Add(BuildChat(ui, r, animate));

            var side = new ScrollView(ScrollViewMode.Vertical);
            side.name = "summary-side";
            side.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            side.style.width = SideWidth; side.style.flexShrink = 0; side.style.marginLeft = 12;
            side.Add(BuildBill(ui, r, animate));
            side.Add(BuildTeam(ui, r));
            body.Add(side);
        }

        // ------------------------------------------------------------ chat

        private static VisualElement BuildChat(GameUi ui, SegmentResult r, bool animate)
        {
            var s = ui.Session;
            var panel = UiKit.Block(UiKit.Panel, 0);
            panel.name = "summary-chat";
            UiKit.Pad(panel, 12);
            panel.style.flexGrow = 1; panel.style.flexShrink = 1; panel.style.minWidth = 0; panel.style.minHeight = 0;
            var head = UiKit.Lbl(UiStrings.ChatTitle, 15, UiKit.Accent, true); head.style.marginBottom = 6;
            panel.Add(head);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.name = "chat-scroll";
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.style.flexGrow = 1; scroll.style.flexShrink = 1; scroll.style.flexBasis = 0; scroll.style.minHeight = 0;
            panel.Add(scroll);

            var bubbles = SummaryChat.Build(s, r);
            if (bubbles.Count == 0) scroll.Add(UiKit.Lbl(UiStrings.ChatEmpty, 13, UiKit.TextDim));
            for (int i = 0; i < bubbles.Count; i++)
            {
                var row = Bubble(s, bubbles[i]);
                row.name = "bubble-" + i;
                if (animate) PopIn(row, i);
                scroll.Add(row);
            }
            return panel;
        }

        private static VisualElement Bubble(GameSession s, ChatBubble b)
        {
            var p = s.RosterPlayer(b.SpeakerId);
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row; row.style.alignItems = Align.FlexStart; row.style.flexShrink = 0;
            row.style.marginBottom = b.Continuation ? 4 : 8;
            if (b.Reply) row.style.marginLeft = 58;
            if (b.Continuation) row.style.marginTop = -4;

            var face = b.Continuation ? null : Portraits.Of(s, p, 2);
            var slot = new VisualElement();
            slot.style.width = 48; slot.style.flexShrink = 0;
            if (face != null) { UiKit.Frame(face, 2); slot.Add(face); }
            row.Add(slot);

            var box = new VisualElement();
            box.name = "bubble";
            box.style.position = Position.Relative;
            box.style.marginLeft = 14; box.style.flexShrink = 1; box.style.minWidth = 0; box.style.maxWidth = 640;
            box.style.backgroundColor = Color.white;
            UiKit.Frame(box, 2);
            box.style.paddingLeft = box.style.paddingRight = 10; box.style.paddingTop = 6; box.style.paddingBottom = 6;
            if (!b.Continuation) box.Add(Tail());

            if (!b.Continuation)
            {
                var who = UiKit.Row(18);
                who.Add(UiKit.Lbl(p != null ? p.Name : "", 12, UiKit.Text, true));
                if (p != null)
                {
                    var card = s.ToCard(p);
                    var meta = UiKit.Lbl(card.LaneName + UiStrings.TraitSeparator + string.Join(UiStrings.TraitSeparator, card.TraitNames), 11, UiKit.TextDim);
                    meta.style.marginLeft = 6; who.Add(meta);
                }
                if (b.EventTitle != null) who.Add(EventTag(b));
                box.Add(who);
            }
            else if (b.EventTitle != null) { var who = UiKit.Row(18); who.Add(EventTag(b)); box.Add(who); }

            var text = ChoicePopup.Wrap(UiKit.Lbl(b.Text.Replace(' ', ' '), 14, UiKit.Text));
            text.name = "bubble-text";
            text.style.marginTop = 1;
            box.Add(text);
            if (b.Chips.Count > 0)
            {
                var chips = new VisualElement();
                chips.style.flexDirection = FlexDirection.Row; chips.style.flexWrap = Wrap.Wrap; chips.style.marginTop = 3;
                foreach (var c in b.Chips)
                {
                    var l = UiKit.Lbl(c.Text, 12, ChoicePopup.SentimentColor(c.Sentiment), c.Sentiment != 0);
                    l.style.backgroundColor = UiKit.PanelLight;
                    l.style.paddingLeft = l.style.paddingRight = 5; l.style.marginRight = 6; l.style.marginTop = 2;
                    chips.Add(l);
                }
                box.Add(chips);
            }
            row.Add(box);
            return row;
        }

        private static VisualElement EventTag(ChatBubble b)
        {
            var tag = UiKit.Block(b.Tone == EventTone.Bad ? UiKit.Bad : b.Tone == EventTone.Good ? UiKit.Primary : UiKit.Confirm, 0);
            tag.name = "event-tag";
            tag.style.marginLeft = 6; tag.style.paddingLeft = tag.style.paddingRight = 5; tag.style.justifyContent = Justify.Center;
            UiKit.Frame(tag, 1);
            tag.Add(UiKit.Lbl(b.EventTitle, 11, UiKit.Text, true));
            return tag;
        }

        // The little speech-bubble tail pointing at the avatar: a white square turned 45 degrees with two ink edges.
        private static VisualElement Tail()
        {
            var t = new VisualElement();
            t.style.position = Position.Absolute; t.style.left = -8; t.style.top = 14; t.style.width = 10; t.style.height = 10;
            t.style.backgroundColor = Color.white;
            t.style.borderLeftWidth = 2; t.style.borderBottomWidth = 2;
            t.style.borderLeftColor = t.style.borderBottomColor = UiKit.Ink;
            t.style.rotate = new Rotate(new Angle(45f, AngleUnit.Degree));
            t.pickingMode = PickingMode.Ignore;
            return t;
        }

        // Fade and slide in, all bubbles together with a tiny stagger.
        private static void PopIn(VisualElement e, int index)
        {
            e.style.opacity = 0f;
            e.style.translate = new Translate(-16f, 0f);
            e.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("opacity"), new StylePropertyName("translate") };
            var dur = new TimeValue(0.3f, TimeUnit.Second);
            e.style.transitionDuration = new List<TimeValue> { dur, dur };
            var delay = new TimeValue(Mathf.Min(index, 12) * 0.04f, TimeUnit.Second);
            e.style.transitionDelay = new List<TimeValue> { delay, delay };
            e.style.transitionTimingFunction = new List<EasingFunction> { new EasingFunction(EasingMode.EaseOut), new EasingFunction(EasingMode.EaseOutBack) };
            e.schedule.Execute(() => { e.style.opacity = 1f; e.style.translate = new Translate(0f, 0f); }).StartingIn(30);
        }

        // ------------------------------------------------------------ bill

        private static VisualElement BuildBill(GameUi ui, SegmentResult r, bool animate)
        {
            var s = ui.Session;
            var bill = SummaryBill.Build(r, s.PlayerName, (e, key) => ui.EventText(key, e.PlayerId, e.PartnerId), s.Team.Roster.Count);
            var col = new VisualElement();
            col.name = "bill";
            col.style.flexShrink = 0; col.style.marginBottom = 10;
            col.Add(Edge(true));

            var paper = new VisualElement();
            paper.style.backgroundColor = Paper; paper.style.position = Position.Relative;
            paper.style.borderLeftWidth = paper.style.borderRightWidth = 3; paper.style.borderLeftColor = paper.style.borderRightColor = UiKit.Ink;
            paper.style.paddingLeft = paper.style.paddingRight = 18; paper.style.paddingTop = 6; paper.style.paddingBottom = 8;
            col.Add(paper);

            var t1 = UiKit.Lbl(string.Format(UiStrings.BillTitleFormat, s.Team.Name, r.SegmentNumber), 15, UiKit.Text, true);
            t1.style.unityTextAlign = TextAnchor.MiddleCenter; paper.Add(t1);
            int year = s.Season != null ? s.Season.Year : 1;
            var t2 = UiKit.Lbl(string.Format(UiStrings.BillSubFormat, year, (year - 1) * s.SegmentsPerYear + r.SegmentNumber), 11, UiKit.TextDim);
            t2.style.unityTextAlign = TextAnchor.MiddleCenter; t2.style.marginBottom = 4; paper.Add(t2);

            paper.Add(SectionLabel(UiStrings.BillIncome));
            foreach (var l in bill.Lines) if (l.Kind == BillLineKind.Income) AddLine(paper, l);
            paper.Add(SectionLabel(UiStrings.BillExpense));
            foreach (var l in bill.Lines) if (l.Kind == BillLineKind.Expense) AddLine(paper, l);
            paper.Add(Dashes());
            paper.Add(Leader(UiStrings.Income, "", UiKit.YuanDelta(bill.IncomeTotal), UiKit.Good, 13, false));
            paper.Add(Leader(UiStrings.Expenses, "", UiKit.Yuan(-bill.ExpenseTotal), UiKit.Bad, 13, false));
            var net = Leader(UiStrings.BillNet, "", UiKit.YuanDelta(bill.Net), bill.Net >= 0 ? UiKit.Good : UiKit.Bad, 15, true);
            net.name = "bill-net";
            paper.Add(net);
            paper.Add(Dashes());
            paper.Add(Leader(UiStrings.Funds, "", UiKit.N0(bill.FundsBefore) + " → " + UiKit.N0(bill.FundsAfter), UiKit.Text, 13, false));
            foreach (var m in bill.Remarks)
            {
                var l = ChoicePopup.Wrap(UiKit.Lbl(m, 11, UiKit.TextDim));
                l.style.marginTop = 2; paper.Add(l);
            }
            paper.Add(Stamp(bill.Net >= 0, animate));
            col.Add(Edge(false));
            return col;
        }

        private static void AddLine(VisualElement parent, BillLine l)
        {
            bool income = l.Kind == BillLineKind.Income;
            parent.Add(Leader(l.Label, l.Who, income ? UiKit.YuanDelta(l.Amount) : UiKit.Yuan(-l.Amount),
                l.Amount == 0 ? UiKit.TextDim : income ? UiKit.Good : UiKit.Bad, 13, false));
            if (l.Note.Length > 0)
            {
                var n = ChoicePopup.Wrap(UiKit.Lbl(l.Note, 11, UiKit.TextDim));
                n.style.marginLeft = 12; parent.Add(n);
            }
        }

        // label  who ·········· value
        private static VisualElement Leader(string label, string who, string value, Color color, int size, bool bold)
        {
            var row = UiKit.Row(size + 8);
            row.Add(UiKit.Lbl(label, size, UiKit.Text, bold));
            if (!string.IsNullOrEmpty(who))
            {
                var w = UiKit.Ellipsis(UiKit.Lbl(who, 11, UiKit.TextDim));
                w.style.marginLeft = 6; w.style.flexShrink = 1; w.style.maxWidth = 150;
                row.Add(w);
            }
            var dots = UiKit.Lbl(new string('·', 80), 12, new Color(UiKit.Ink.r, UiKit.Ink.g, UiKit.Ink.b, 0.35f));
            dots.style.flexGrow = 1; dots.style.flexShrink = 1; dots.style.minWidth = 12; dots.style.overflow = Overflow.Hidden;
            dots.style.whiteSpace = WhiteSpace.NoWrap; dots.style.marginLeft = 6; dots.style.marginRight = 6;
            row.Add(dots);
            var v = UiKit.Lbl(value, size, color, true);
            v.style.flexShrink = 0;
            row.Add(v);
            return row;
        }

        private static Label SectionLabel(string text)
        {
            var l = UiKit.Lbl(text, 12, UiKit.TextDim, true);
            l.style.marginTop = 6;
            return l;
        }

        private static VisualElement Dashes()
        {
            var d = new VisualElement();
            d.style.flexDirection = FlexDirection.Row; d.style.marginTop = 6; d.style.marginBottom = 6; d.style.height = 2; d.style.overflow = Overflow.Hidden;
            for (int i = 0; i < 40; i++)
            {
                var seg = new VisualElement();
                seg.style.width = 6; seg.style.height = 2; seg.style.marginRight = 4; seg.style.flexShrink = 0;
                seg.style.backgroundColor = UiKit.Ink;
                d.Add(seg);
            }
            return d;
        }

        // Torn-paper edge: paper-coloured teeth with an ink outline.
        private static VisualElement Edge(bool top)
        {
            var e = new VisualElement();
            e.style.height = 9; e.style.flexShrink = 0;
            e.generateVisualContent += ctx =>
            {
                float w = e.contentRect.width, h = e.contentRect.height;
                if (w <= 0f) return;
                var p = ctx.painter2D;
                const float step = 12f;
                float baseY = top ? h : 0f, tipY = top ? 1.5f : h - 1.5f;
                p.fillColor = Paper;
                p.BeginPath();
                p.MoveTo(new Vector2(0f, baseY));
                for (float x = 0f; x < w; x += step)
                {
                    p.LineTo(new Vector2(Mathf.Min(x + step / 2f, w), tipY));
                    p.LineTo(new Vector2(Mathf.Min(x + step, w), baseY));
                }
                p.ClosePath();
                p.Fill();
                p.strokeColor = UiKit.Ink; p.lineWidth = 2.5f;
                p.BeginPath();
                p.MoveTo(new Vector2(1.5f, baseY));
                for (float x = 0f; x < w; x += step)
                {
                    p.LineTo(new Vector2(Mathf.Min(x + step / 2f, w - 1.5f), tipY));
                    p.LineTo(new Vector2(Mathf.Min(x + step, w - 1.5f), baseY));
                }
                p.Stroke();
            };
            return e;
        }

        private static VisualElement Stamp(bool profit, bool animate)
        {
            var c = profit ? UiKit.Good : UiKit.Bad;
            var st = new VisualElement();
            st.name = profit ? "stamp-profit" : "stamp-loss";
            st.pickingMode = PickingMode.Ignore;
            st.style.alignSelf = Align.FlexEnd; st.style.marginTop = 6; st.style.marginRight = 6;
            st.style.borderTopWidth = st.style.borderBottomWidth = st.style.borderLeftWidth = st.style.borderRightWidth = 3;
            st.style.borderTopColor = st.style.borderBottomColor = st.style.borderLeftColor = st.style.borderRightColor = c;
            st.style.paddingLeft = st.style.paddingRight = 8;
            st.style.rotate = new Rotate(new Angle(-14f, AngleUnit.Degree));
            st.style.opacity = 0.85f;
            st.Add(UiKit.Lbl(profit ? UiStrings.StampProfit : UiStrings.StampLoss, 20, c, true));
            if (animate)
            {
                st.style.scale = new Scale(new Vector3(1.8f, 1.8f, 1f));
                st.style.opacity = 0f;
                st.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("scale"), new StylePropertyName("opacity") };
                var dur = new TimeValue(0.22f, TimeUnit.Second);
                st.style.transitionDuration = new List<TimeValue> { dur, dur };
                var delay = new TimeValue(0.35f, TimeUnit.Second);
                st.style.transitionDelay = new List<TimeValue> { delay, delay };
                st.schedule.Execute(() => { st.style.scale = new Scale(Vector3.one); st.style.opacity = 0.85f; }).StartingIn(30);
            }
            return st;
        }

        // ------------------------------------------------------------ team changes

        private static VisualElement BuildTeam(GameUi ui, SegmentResult r)
        {
            var s = ui.Session;
            var sec = UiKit.Block(UiKit.Panel, 0);
            sec.name = "team-changes";
            UiKit.Pad(sec, 10); sec.style.flexShrink = 0;
            var t = UiKit.Lbl(UiStrings.TeamChanges, 15, UiKit.Accent, true); t.style.marginBottom = 4;
            sec.Add(t);
            Change(sec, UiStrings.Popularity, UiKit.F1(r.PopularityBefore), UiKit.F1(r.PopularityAfter), r.PopularityAfter - r.PopularityBefore);
            Change(sec, UiStrings.Chemistry, UiKit.F1(r.ChemistryBefore), UiKit.F1(r.ChemistryAfter), r.ChemistryAfter - r.ChemistryBefore);
            for (int k = 0; k < 3; k++)
            {
                var b = r.PhaseStrengthBefore; var a = r.PhaseStrengthAfter;
                string label = UiStrings.Strength + UiStrings.GrowthPhaseName(k);
                if (b == null || a == null) continue;
                Change(sec, label, UiKit.F1(b[k]), UiKit.F1(a[k]), a[k] - b[k]);
            }
            // Specialty changes stay visible here too (growth.md "Game Feel"); the players also mention them in the chat.
            foreach (var p in r.Summary.Players)
            {
                foreach (var id in p.SpecialtiesGained)
                {
                    var l = UiKit.Lbl(string.Format(UiStrings.SpecialtyGainedFormat, s.PlayerName(p.PlayerId), s.SpecialtyName(id)), 13, UiKit.Good, true);
                    l.name = "specialty-gained"; sec.Add(l);
                }
                foreach (var id in p.SpecialtiesLost)
                {
                    var l = UiKit.Lbl(string.Format(UiStrings.SpecialtyLostFormat, s.PlayerName(p.PlayerId), s.SpecialtyName(id)), 13, UiKit.Bad, true);
                    l.name = "specialty-lost"; sec.Add(l);
                }
            }
            // Club events without a player and without money (they have no bubble and no bill line).
            foreach (var e in r.Summary.Events)
            {
                if (e.PlayerId.HasValue || e.FundsDelta != 0) continue;
                var row = new VisualElement(); row.style.marginTop = 4;
                row.Add(UiKit.Lbl(ui.EventText(e.TitleKey, null, null), 13, ChoicePopup.ToneColor(e.Tone), true));
                row.Add(ChoicePopup.Wrap(UiKit.Lbl(ui.EventText(e.TextKey, null, null, e.Serial, null), 11, UiKit.TextDim)));
                row.Add(ChoicePopup.PhraseRow(EventEffectText.DescribeAll(e.Effects, true, false), 12));
                row.name = "club-event";
                sec.Add(row);
            }
            return sec;
        }

        private static void Change(VisualElement parent, string label, string before, string after, float d)
        {
            var row = UiKit.Row(22);
            var l = UiKit.Lbl(label, 13, UiKit.TextDim); l.style.width = 90; row.Add(l);
            row.Add(UiKit.Spacer());
            row.Add(UiKit.Lbl(string.Format(UiStrings.BeforeAfterFormat, before, after), 13));
            var dl = UiKit.Lbl(UiKit.Delta(d), 13, UiKit.DeltaColor(d), true); dl.style.width = 48; dl.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(dl);
            parent.Add(row);
        }
    }
}
