using EsportsManager.Session;
using EsportsManager.Teams;
using UnityEngine;
using UnityEngine.UIElements;

namespace EsportsManager.UI
{
    /// <summary>
    /// Relationship pop-up (design/gdd/relationships.md AC10): the notable pairs of the roster (CPs and |R| at or beyond the
    /// "合拍" / "不和" bounds) with both portraits, names, tier, a centred value bar and the CP badge. Display only.
    /// </summary>
    public static class RelationsPopup
    {
        private const float BarWidth = 200f;

        /// <summary>Builds the overlay into the root.</summary>
        public static void Build(GameUi ui, VisualElement root)
        {
            var s = ui.Session;
            var overlay = new VisualElement();
            overlay.name = "relations-popup";
            overlay.style.position = Position.Absolute;
            overlay.style.left = overlay.style.top = overlay.style.right = overlay.style.bottom = 0;
            overlay.style.backgroundColor = UiKit.Overlay;
            overlay.style.alignItems = Align.Center; overlay.style.justifyContent = Justify.Center;

            var box = UiKit.Block(UiKit.Panel, 8);
            box.style.width = 820; UiKit.Pad(box, 14);
            box.style.borderTopWidth = 4; box.style.borderTopColor = UiKit.Primary;

            var title = UiKit.Row(30);
            title.Add(UiKit.Lbl(UiStrings.RelationsTitle, 20, UiKit.Text, true));
            box.Add(title);
            var hint = UiKit.Lbl(UiStrings.RelationsHint, 12, UiKit.TextDim);
            hint.style.whiteSpace = WhiteSpace.Normal; hint.style.marginBottom = 8;
            box.Add(hint);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.name = "relations-list";
            scroll.style.maxHeight = 440;
            int shown = 0, others = 0;
            foreach (var r in s.RelationsView())
            {
                if (r.Cp == CpKind.None && r.Tier == RelationTier.Neutral) { others++; continue; }
                scroll.Add(Row(s, r));
                shown++;
            }
            if (shown == 0) scroll.Add(UiKit.Lbl(UiStrings.RelationsNone, 13, UiKit.TextDim));
            box.Add(scroll);
            if (shown > 0 && others > 0)
            {
                var o = UiKit.Lbl(string.Format(UiStrings.RelationsOthersFormat, others), 12, UiKit.TextDim);
                o.style.marginTop = 6;
                box.Add(o);
            }

            var buttons = UiKit.Row(34);
            buttons.style.marginTop = 8;
            buttons.Add(UiKit.Spacer());
            var close = UiKit.Btn(UiStrings.PopupClose, ui.CloseRelations, UiKit.PanelLight);
            close.name = "relations-close";
            buttons.Add(close);
            box.Add(buttons);

            overlay.Add(box);
            root.Add(overlay);
        }

        private static VisualElement Row(GameSession s, PairRelationView r)
        {
            var row = UiKit.Row(64);
            row.name = "pair-" + r.A.Id + "-" + r.B.Id;
            row.style.marginBottom = 4; row.style.paddingLeft = 6; row.style.paddingRight = 6;
            row.style.backgroundColor = UiKit.PanelLight;

            var faces = new VisualElement();
            faces.style.flexDirection = FlexDirection.Row; faces.style.flexShrink = 0; faces.style.marginRight = 8;
            var fa = Portraits.Of(s, r.A, 2); if (fa != null) faces.Add(fa);
            var fb = Portraits.Of(s, r.B, 2); if (fb != null) { fb.style.marginLeft = 2; faces.Add(fb); }
            row.Add(faces);

            var names = UiKit.Lbl(r.A.Name + " × " + r.B.Name, 15, UiKit.Text, true);
            names.style.width = 220; names.style.flexShrink = 0;
            row.Add(names);

            var tier = UiKit.Lbl(UiStrings.TierName(r.Tier), 14, TierColor(r.Tier), true);
            tier.name = "tier"; tier.style.width = 60; tier.style.flexShrink = 0;
            row.Add(tier);

            row.Add(Bar(r.Value, TierColor(r.Tier)));
            var num = UiKit.Lbl(UiKit.Int(r.Value), 13, UiKit.TextDim);
            num.style.width = 40; num.style.marginLeft = 6; num.style.unityTextAlign = TextAnchor.MiddleRight; num.style.flexShrink = 0;
            row.Add(num);

            row.Add(UiKit.Spacer());
            if (r.Cp != CpKind.None)
            {
                var badge = UiKit.Block(UiKit.Primary, 0);
                badge.name = "cp-badge";
                badge.style.paddingLeft = badge.style.paddingRight = 6; badge.style.height = 22; badge.style.justifyContent = Justify.Center;
                UiKit.Frame(badge, 2);
                badge.Add(UiKit.Lbl("♥ " + UiStrings.CpName(r.Cp), 12, UiKit.Text, true));
                row.Add(badge);
            }
            return row;
        }

        // A bar centred on 0: the fill grows right for positive values and left for negative ones.
        private static VisualElement Bar(float value, Color color)
        {
            var bar = new VisualElement();
            bar.style.width = BarWidth; bar.style.height = 12; bar.style.flexShrink = 0;
            bar.style.backgroundColor = new Color(1f, 1f, 1f, 0.7f);
            UiKit.Frame(bar, 2);
            float half = BarWidth / 2f - 2f;
            float w = Mathf.Clamp01(Mathf.Abs(value) / 100f) * half;
            var fill = new VisualElement();
            fill.style.position = Position.Absolute; fill.style.top = 0; fill.style.bottom = 0;
            fill.style.width = w;
            fill.style.left = value >= 0 ? half : half - w;
            fill.style.backgroundColor = color;
            bar.Add(fill);
            var mid = new VisualElement();
            mid.style.position = Position.Absolute; mid.style.top = 0; mid.style.bottom = 0; mid.style.left = half - 1; mid.style.width = 2;
            mid.style.backgroundColor = UiKit.Text;
            bar.Add(mid);
            return bar;
        }

        private static Color TierColor(RelationTier t)
        {
            switch (t)
            {
                case RelationTier.Feud: return UiKit.Bad;
                case RelationTier.Bad: return UiKit.Warn;
                case RelationTier.Good: return UiKit.Good;
                case RelationTier.Best: return UiKit.Accent;
                default: return UiKit.TextDim;
            }
        }
    }
}
