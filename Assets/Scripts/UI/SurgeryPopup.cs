using EsportsManager.Avatars;
using EsportsManager.Session;
using UnityEngine;
using UnityEngine.UIElements;

namespace EsportsManager.UI
{
    /// <summary>
    /// Surgery pop-up (design/gdd/appearance.md 3.3): current and drafted portrait with looks, one ◀ ▶ row per slot showing the
    /// option, its part score and the procedure price, the met harmony rules, the quote with the failure risk and the result.
    /// Display only: changes go through <see cref="GameUi"/>.
    /// </summary>
    public static class SurgeryPopup
    {
        private const int Scale = 5;

        /// <summary>Builds the overlay into the root.</summary>
        public static void Build(GameUi ui, VisualElement root)
        {
            var s = ui.Session;
            if (ui.SurgeryPlayer == null || ui.SurgeryDraft == null || s.Appearances == null) return;
            var p = s.RosterPlayer(ui.SurgeryPlayer.Value);
            if (p == null) return;
            var cfg = s.Appearances.Config;
            var current = s.AppearanceOf(p);
            var draft = ui.SurgeryDraft;
            var err = s.CheckSurgery(p.Id, draft, out var quote);

            var overlay = new VisualElement();
            overlay.name = "surgery-popup";
            overlay.style.position = Position.Absolute;
            overlay.style.left = overlay.style.top = overlay.style.right = overlay.style.bottom = 0;
            overlay.style.backgroundColor = UiKit.Overlay;
            overlay.style.alignItems = Align.Center; overlay.style.justifyContent = Justify.Center;

            var box = UiKit.Block(UiKit.Panel, 8);
            box.style.width = 860; UiKit.Pad(box, 14);
            box.style.borderTopWidth = 4; box.style.borderTopColor = UiKit.Accent;

            var title = UiKit.Row(30);
            title.Add(UiKit.Lbl(string.Format(UiStrings.SurgeryTitleFormat, p.Name), 20, UiKit.Text, true));
            title.Add(UiKit.Spacer());
            title.Add(UiKit.Lbl(UiKit.Yuan(s.Team.Funds), 14, s.Team.Funds < 0 ? UiKit.Bad : UiKit.Good, true));
            box.Add(title);

            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row; body.style.marginTop = 6;
            box.Add(body);

            // Left: portraits, looks and harmony
            var left = new VisualElement();
            left.style.width = 290; left.style.marginRight = 12; left.style.flexShrink = 0;
            var faces = new VisualElement();
            faces.style.flexDirection = FlexDirection.Row; faces.style.justifyContent = Justify.SpaceBetween;
            var kit = s.KitOfPlayer(p);
            float looksAfter = quote != null ? Mathf.Clamp(p.Looks + quote.ScoreAfter - quote.ScoreBefore, 0f, 100f) : p.Looks;
            faces.Add(Face(s, current, kit, UiStrings.SurgeryNow, p.Looks, "surgery-before"));
            faces.Add(Face(s, draft, kit, UiStrings.SurgeryAfter, looksAfter, "surgery-after"));
            left.Add(faces);
            left.Add(Section(UiStrings.HarmonyTitle));
            var rules = s.Appearances.MetRules(draft);
            if (rules.Count == 0) left.Add(UiKit.Lbl(UiStrings.HarmonyNone, 12, UiKit.TextDim));
            foreach (var r in rules)
                left.Add(UiKit.Lbl(string.Format(UiStrings.HarmonyRuleFormat, OptName(cfg, r.a), OptName(cfg, r.b), UiKit.Delta(r.delta)), 13,
                    r.delta >= 0 ? UiKit.Good : UiKit.Bad));
            body.Add(left);

            // Right: one row per slot
            var right = new VisualElement();
            right.name = "surgery-slots";
            right.style.flexGrow = 1; right.style.flexShrink = 1; right.style.minWidth = 0;
            right.Add(Section(UiStrings.SurgeryParts));
            foreach (var id in AppearanceSlots.All) right.Add(SlotRow(ui, cfg.GetSlot(id), current, draft));
            body.Add(right);

            // Quote, risk, result
            var foot = new VisualElement();
            foot.style.marginTop = 8;
            if (quote != null && quote.Lines.Count > 0)
            {
                var q = UiKit.Lbl(string.Format(UiStrings.SurgeryTotalFormat, UiKit.Yuan(quote.Total)), 16, UiKit.Warn, true);
                q.name = "surgery-total";
                foot.Add(q);
                if (quote.AnySurgical)
                    foot.Add(UiKit.Lbl(string.Format(UiStrings.SurgeryRiskFormat, UiKit.Pct(cfg.surgery.fail_chance)), 12, UiKit.Warn));
            }
            else foot.Add(UiKit.Lbl(UiStrings.SurgeryPickHint, 13, UiKit.TextDim));
            string note = ui.SurgeryNote ?? (err != SurgeryError.None && err != SurgeryError.NoChange ? UiStrings.SurgeryErrorText(err) : null);
            if (note != null)
            {
                var n = UiKit.Lbl(note, 14, ui.SurgeryNote != null && !ui.SurgeryNoteBad ? UiKit.Good : UiKit.Bad, true);
                n.name = "surgery-note";
                n.style.marginTop = 4; n.style.whiteSpace = WhiteSpace.Normal;
                foot.Add(n);
            }
            box.Add(foot);

            var buttons = UiKit.Row(34);
            buttons.style.marginTop = 8;
            buttons.Add(UiKit.Spacer());
            buttons.Add(UiKit.Btn(UiStrings.SurgeryReset, ui.ResetSurgery, UiKit.PanelLight, quote != null && quote.Lines.Count > 0));
            var ok = UiKit.Btn(UiStrings.SurgeryConfirm, ui.ConfirmSurgery, UiKit.Good, err == SurgeryError.None, 14);
            ok.name = "surgery-confirm";
            buttons.Add(ok);
            var close = UiKit.Btn(UiStrings.PopupClose, ui.CloseSurgery, UiKit.PanelLight);
            close.name = "surgery-close";
            buttons.Add(close);
            box.Add(buttons);

            overlay.Add(box);
            root.Add(overlay);
        }

        private static VisualElement Face(GameSession s, Appearance a, Kit kit, string label, float looks, string name)
        {
            var col = new VisualElement();
            col.name = name;
            col.style.alignItems = Align.Center;
            col.Add(UiKit.Lbl(label, 12, UiKit.TextDim));
            var img = Portraits.Of(s, a, kit, Scale);
            if (img != null) { img.style.marginTop = 2; img.style.marginBottom = 2; col.Add(img); }
            col.Add(UiKit.Lbl(string.Format(UiStrings.LooksValueFormat, UiKit.Int(looks)), 15, UiKit.Scale(looks), true));
            return col;
        }

        private static VisualElement SlotRow(GameUi ui, AppearanceConfig.Slot slot, Appearance current, Appearance draft)
        {
            bool changed = current[slot.id] != draft[slot.id];
            var row = UiKit.Block(changed ? UiKit.PanelLight : Color.clear, 3);
            row.name = "slot-" + slot.id;
            row.style.flexDirection = FlexDirection.Row; row.style.alignItems = Align.Center;
            row.style.height = 30; row.style.marginBottom = 2; row.style.paddingLeft = 6; row.style.paddingRight = 6;
            if (changed) { row.style.borderLeftWidth = 3; row.style.borderLeftColor = UiKit.Accent; }

            var name = UiKit.Lbl(slot.name, 13, UiKit.TextDim);
            name.style.width = 70; name.style.flexShrink = 0;
            row.Add(name);
            var opt = slot.Find(draft[slot.id]);
            string text = slot.Scored ? string.Format(UiStrings.PartScoreFormat, opt.name, UiKit.Int(opt.score)) : opt.name;
            if (slot.changeable)
            {
                string id = slot.id;
                row.Add(Arrow("◀", () => ui.StepSurgerySlot(id, -1), "prev-" + id));
                var l = UiKit.Lbl(text, 14, changed ? UiKit.Text : UiKit.Text, changed);
                l.style.width = 120; l.style.unityTextAlign = TextAnchor.MiddleCenter; l.style.flexShrink = 0;
                l.name = "opt-" + id;
                row.Add(l);
                row.Add(Arrow("▶", () => ui.StepSurgerySlot(id, +1), "next-" + id));
            }
            else
            {
                var l = UiKit.Lbl(text, 14, UiKit.Text);
                l.style.width = 120 + 2 * 30; l.style.unityTextAlign = TextAnchor.MiddleCenter; l.style.flexShrink = 0;
                row.Add(l);
            }
            row.Add(UiKit.Spacer());
            if (!slot.changeable) row.Add(UiKit.Lbl(UiStrings.SurgeryInborn, 12, UiKit.TextDim));
            else
            {
                string price = slot.price > 0 ? UiKit.Yuan(slot.price) : UiStrings.SurgeryFree;
                var tag = UiKit.Lbl(slot.procedure + "  " + price, 12, changed ? UiKit.Warn : UiKit.TextDim, changed);
                tag.style.flexShrink = 0;
                row.Add(tag);
                if (slot.surgical)
                {
                    var st = UiKit.Block(UiKit.Bad, 3);
                    st.style.marginLeft = 6; st.style.paddingLeft = st.style.paddingRight = 4; st.style.height = 16; st.style.justifyContent = Justify.Center;
                    st.Add(UiKit.Lbl(UiStrings.SurgicalTag, 10, UiKit.Text));
                    row.Add(st);
                }
            }
            return row;
        }

        private static Button Arrow(string text, System.Action click, string name)
        {
            var b = UiKit.Btn(text, click, UiKit.PanelLight, true, 12);
            b.name = name;
            b.style.width = 26; b.style.height = 22; b.style.marginRight = 2; b.style.marginLeft = 2;
            b.style.paddingLeft = b.style.paddingRight = 0;
            return b;
        }

        private static string OptName(AppearanceConfig cfg, string slotOption)
        {
            int i = slotOption.IndexOf(':');
            return cfg.GetSlot(slotOption.Substring(0, i)).Find(slotOption.Substring(i + 1)).name;
        }

        private static Label Section(string text)
        {
            var l = UiKit.Lbl(text, 13, UiKit.Accent, true);
            l.style.marginTop = 8; l.style.marginBottom = 4;
            return l;
        }
    }
}
