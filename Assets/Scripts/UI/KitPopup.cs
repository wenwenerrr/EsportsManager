using EsportsManager.Avatars;
using EsportsManager.Session;
using UnityEngine;
using UnityEngine.UIElements;

namespace EsportsManager.UI
{
    /// <summary>
    /// Kit pop-up (design/gdd/appearance.md 3.4): roster preview in the drafted kit, cut / pattern buttons, primary and secondary
    /// colour swatches, the fee and the result. Display only: changes go through <see cref="GameUi"/>.
    /// </summary>
    public static class KitPopup
    {
        /// <summary>Builds the overlay into the root.</summary>
        public static void Build(GameUi ui, VisualElement root)
        {
            var s = ui.Session;
            var draft = ui.KitDraft;
            if (draft == null || s.Appearances == null) return;
            var k = s.Appearances.Config.kit;

            var overlay = new VisualElement();
            overlay.name = "kit-popup";
            overlay.style.position = Position.Absolute;
            overlay.style.left = overlay.style.top = overlay.style.right = overlay.style.bottom = 0;
            overlay.style.backgroundColor = UiKit.Overlay;
            overlay.style.alignItems = Align.Center; overlay.style.justifyContent = Justify.Center;

            var box = UiKit.Block(UiKit.Panel, 8);
            box.style.width = 760; UiKit.Pad(box, 14);
            box.style.borderTopWidth = 4; box.style.borderTopColor = UiKit.Accent;

            var title = UiKit.Row(30);
            title.Add(UiKit.Lbl(UiStrings.KitTitle, 20, UiKit.Text, true));
            title.Add(UiKit.Spacer());
            title.Add(UiKit.Lbl(UiKit.Yuan(s.Team.Funds), 14, s.Team.Funds < 0 ? UiKit.Bad : UiKit.Good, true));
            box.Add(title);

            var preview = new VisualElement();
            preview.name = "kit-preview";
            preview.style.flexDirection = FlexDirection.Row; preview.style.justifyContent = Justify.Center; preview.style.marginTop = 6;
            int n = 0;
            foreach (var p in s.Team.Roster)
            {
                if (n++ >= 5) break;
                var img = Portraits.Of(s, s.AppearanceOf(p), draft, 4);
                if (img == null) continue;
                img.style.marginLeft = img.style.marginRight = 4;
                preview.Add(img);
            }
            box.Add(preview);

            box.Add(Section(UiStrings.KitCut));
            box.Add(Choices(ui, k.cuts, draft.Cut, 0, "kit-cut-"));
            box.Add(Section(UiStrings.KitPattern));
            box.Add(Choices(ui, k.patterns, draft.Pattern, 1, "kit-pattern-"));
            box.Add(Section(UiStrings.KitPrimary));
            box.Add(Swatches(ui, k.colors, draft.Primary, 2, "kit-primary-"));
            box.Add(Section(UiStrings.KitSecondary));
            box.Add(Swatches(ui, k.colors, draft.Secondary, 3, "kit-secondary-"));

            long fee = s.KitChangeFee;
            var feeText = fee == 0 ? string.Format(UiStrings.KitFirstFree, UiKit.Yuan(s.Appearances.Config.kit_change_fee))
                : string.Format(UiStrings.KitFeeFormat, UiKit.Yuan(fee));
            var fl = UiKit.Lbl(feeText, 13, fee == 0 ? UiKit.Good : UiKit.Warn, true);
            fl.name = "kit-fee"; fl.style.marginTop = 10;
            box.Add(fl);
            var err = s.CheckKitChange(draft);
            string note = ui.KitNote ?? (err != KitError.None && err != KitError.NoChange ? UiStrings.KitErrorText(err) : null);
            if (note != null) { var nl = UiKit.Lbl(note, 13, UiKit.Bad, true); nl.name = "kit-note"; box.Add(nl); }

            var buttons = UiKit.Row(34);
            buttons.style.marginTop = 8;
            buttons.Add(UiKit.Spacer());
            var ok = UiKit.Btn(UiStrings.KitConfirm, ui.ConfirmKit, UiKit.Good, err == KitError.None, 14);
            ok.name = "kit-confirm";
            buttons.Add(ok);
            buttons.Add(UiKit.Btn(UiStrings.PopupClose, ui.CloseKit, UiKit.PanelLight));
            box.Add(buttons);

            overlay.Add(box);
            root.Add(overlay);
        }

        private static VisualElement Choices(GameUi ui, AppearanceConfig.NamedId[] items, string selected, int field, string prefix)
        {
            var row = UiKit.Row(30);
            foreach (var it in items)
            {
                string id = it.id;
                bool sel = id == selected;
                var b = UiKit.Btn(it.name, () => ui.SetKitField(field, id), sel ? UiKit.Accent : UiKit.PanelLight, true, 13);
                b.name = prefix + id;
                if (sel) { b.style.borderBottomWidth = 3; b.style.borderBottomColor = UiKit.Text; }
                row.Add(b);
            }
            return row;
        }

        private static VisualElement Swatches(GameUi ui, AppearanceConfig.NamedId[] colors, string selected, int field, string prefix)
        {
            var row = UiKit.Row(34);
            foreach (var c in colors)
            {
                string id = c.id;
                bool sel = id == selected;
                var sw = UiKit.Block(AvatarRenderer.Hex(c.hex), 4);
                sw.name = prefix + id;
                sw.style.width = 44; sw.style.height = 30; sw.style.marginRight = 6; sw.style.flexShrink = 0;
                sw.style.alignItems = Align.Center; sw.style.justifyContent = Justify.Center;
                float bw = sel ? 3 : 1;
                sw.style.borderTopWidth = sw.style.borderBottomWidth = sw.style.borderLeftWidth = sw.style.borderRightWidth = bw;
                var bc = sel ? UiKit.Text : new Color(1f, 1f, 1f, 0.3f);
                sw.style.borderTopColor = sw.style.borderBottomColor = sw.style.borderLeftColor = sw.style.borderRightColor = bc;
                sw.tooltip = c.name;
                sw.AddManipulator(new Clickable(() => ui.SetKitField(field, id)));
                row.Add(sw);
            }
            return row;
        }

        private static Label Section(string text)
        {
            var l = UiKit.Lbl(text, 13, UiKit.Accent, true);
            l.style.marginTop = 8; l.style.marginBottom = 3;
            return l;
        }
    }
}
