using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace EsportsManager.UI
{
    /// <summary>
    /// Small element factories and the palette. Style "C2 天空蓝" (prototypes/ui-mockups, chosen 2026-11-17): sky-blue checker
    /// floor, cream panels with thick dark pixel borders, flat square chips, chunky buttons with a dark outline and a bottom
    /// shadow. Text is dark ink; <see cref="FixContrast"/> turns ink labels light on dark fills after every render.
    /// </summary>
    public static class UiKit
    {
        public static readonly Color Background = new Color32(159, 211, 242, 255);
        /// <summary>Second colour of the floor checker.</summary>
        public static readonly Color BackgroundCheck = new Color32(174, 219, 245, 255);
        public static readonly Color Panel = new Color32(255, 246, 224, 255);
        public static readonly Color PanelLight = new Color32(242, 228, 196, 255);
        public static readonly Color Text = new Color32(38, 50, 74, 255);
        public static readonly Color TextDim = new Color32(110, 118, 132, 255);
        public static readonly Color Accent = new Color32(58, 128, 214, 255);
        public static readonly Color Good = new Color32(46, 150, 88, 255);
        public static readonly Color Warn = new Color32(214, 140, 30, 255);
        public static readonly Color Bad = new Color32(206, 64, 58, 255);
        /// <summary>Pixel outline colour (panels, buttons, portraits).</summary>
        public static readonly Color Ink = new Color32(38, 50, 74, 255);
        /// <summary>Text on dark fills (set by <see cref="FixContrast"/>).</summary>
        public static readonly Color OnDark = new Color32(255, 246, 224, 255);
        /// <summary>Primary action colour (pink), e.g. 训练.</summary>
        public static readonly Color Primary = new Color32(255, 143, 171, 255);
        /// <summary>Big confirm colour (yellow), e.g. 结算本赛段.</summary>
        public static readonly Color Confirm = new Color32(255, 209, 102, 255);
        /// <summary>Dimmed layer behind pop-ups.</summary>
        public static readonly Color Overlay = new Color(0.10f, 0.16f, 0.28f, 0.45f);
        /// <summary>Backing pill behind a label drawn over a coloured bar, so text stays readable on any fill.</summary>
        public static readonly Color LabelPill = new Color(1f, 0.97f, 0.88f, 0.85f);
        /// <summary>Panel border width (pixel frame).</summary>
        public const float PanelBorder = 3f;

        /// <summary>Numbers are formatted culture-independently so the display does not change with the OS locale.</summary>
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>A single-line label.</summary>
        public static Label Lbl(string text, int size = 13, Color? color = null, bool bold = false)
        {
            var l = new Label(text);
            l.style.fontSize = size;
            l.style.color = color ?? Text;
            l.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.overflow = Overflow.Hidden;
            l.style.unityTextAlign = TextAnchor.MiddleLeft;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            return l;
        }

        /// <summary>Lets a single-line label shrink and end in "…" when it does not fit.</summary>
        public static Label Ellipsis(Label l)
        {
            l.style.flexShrink = 1; l.style.minWidth = 0;
            l.style.textOverflow = TextOverflow.Ellipsis;
            return l;
        }

        /// <summary>A flex row.</summary>
        public static VisualElement Row(float height = 0)
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            if (height > 0) r.style.height = height;
            return r;
        }

        /// <summary>
        /// A coloured block. Pixel style: square corners; a <see cref="Panel"/> block (cards, header boxes, pop-ups) gets the
        /// thick dark pixel frame, other colours stay flat (chips, tags, bars). <paramref name="radius"/> is kept for callers
        /// and ignored.
        /// </summary>
        public static VisualElement Block(Color bg, float radius = 4)
        {
            var b = new VisualElement();
            b.style.backgroundColor = bg;
            if (bg == Panel) Frame(b, PanelBorder);
            return b;
        }

        /// <summary>Dark pixel border of the given width on all sides.</summary>
        public static void Frame(VisualElement e, float width)
        {
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = width;
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = Ink;
        }

        /// <summary>Relative luminance 0-1 (sRGB weights), used to pick ink or light text.</summary>
        public static float Luma(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

        /// <summary>
        /// After a render: every ink or dim label whose nearest filled ancestor is dark gets light text, so colour fills
        /// (blue tags, red banners, dark pills) stay readable without each screen choosing a text colour.
        /// </summary>
        public static void FixContrast(VisualElement root) => Contrast(root, false);

        private static void Contrast(VisualElement e, bool dark)
        {
            var bg = e.style.backgroundColor;
            if (bg.keyword == StyleKeyword.Undefined && bg.value.a > 0.5f) dark = Luma(bg.value) < 0.5f;
            if (e is Label l && !(e is TextElement && e.parent is Button) && dark)
            {
                var c = l.style.color.value;
                if (c == Text) l.style.color = OnDark;
                else if (c == TextDim) l.style.color = new Color(OnDark.r, OnDark.g, OnDark.b, 0.75f);
            }
            foreach (var child in e.Children()) Contrast(child, dark);
        }

        /// <summary>Paints the sky-blue checker floor on a screen root (point-filtered 2x2 texture, 32 px cells).</summary>
        public static void Floor(VisualElement root)
        {
            if (_floor == null)
            {
                _floor = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
                _floor.SetPixels(new[] { BackgroundCheck, Background, Background, BackgroundCheck });
                _floor.Apply();
            }
            root.style.backgroundColor = Background;
            root.style.backgroundImage = new StyleBackground(_floor);
            root.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);
            root.style.backgroundSize = new BackgroundSize(64, 64);
        }

        private static Texture2D _floor;

        /// <summary>Sets the same padding on all sides.</summary>
        public static void Pad(VisualElement e, float p)
        {
            e.style.paddingLeft = e.style.paddingRight = e.style.paddingTop = e.style.paddingBottom = p;
        }

        /// <summary>Sets the same margin on all sides.</summary>
        public static void Margin(VisualElement e, float m)
        {
            e.style.marginLeft = e.style.marginRight = e.style.marginTop = e.style.marginBottom = m;
        }

        /// <summary>Formats a yuan amount with thousands separators and a sign for negatives.</summary>
        public static string Yuan(long v) => (v < 0 ? "-" : "") + UiStrings.Yuan + System.Math.Abs(v).ToString("N0", Inv);

        /// <summary>
        /// A chunky pixel button: dark outline, darker bottom edge, ink or light text by the fill's luminance. Disabled buttons
        /// are greyed and ignore clicks.
        /// </summary>
        public static Button Btn(string text, System.Action onClick, Color bg, bool enabled = true, int size = 13)
        {
            var b = new Button(onClick) { text = text };
            Color fill = !enabled ? (Color)new Color32(226, 220, 204, 255) : bg == PanelLight ? (Color)new Color32(207, 231, 247, 255) : bg;
            b.style.backgroundColor = fill;
            b.style.color = !enabled ? TextDim : Luma(fill) < 0.5f ? OnDark : Text;
            b.style.fontSize = size;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            Frame(b, 2);
            b.style.borderBottomWidth = 4;
            if (!enabled) b.style.borderTopColor = b.style.borderBottomColor = b.style.borderLeftColor = b.style.borderRightColor = new Color(Ink.r, Ink.g, Ink.b, 0.35f);
            b.style.borderTopLeftRadius = b.style.borderTopRightRadius = b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 0;
            b.style.paddingLeft = b.style.paddingRight = 10;
            b.style.paddingTop = b.style.paddingBottom = 0;
            b.style.height = 28; b.style.marginLeft = 0; b.style.marginRight = 6; b.style.marginTop = b.style.marginBottom = 0;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            b.style.whiteSpace = WhiteSpace.NoWrap;
            b.SetEnabled(enabled);
            return b;
        }

        /// <summary>Signed one-decimal delta, e.g. "+1.2" / "-0.5" / "0.0".</summary>
        public static string Delta(float v) => v.ToString("+0.0;-0.0;0.0", Inv);

        /// <summary>One-decimal value, e.g. "52.3".</summary>
        public static string F1(float v) => v.ToString("F1", Inv);

        /// <summary>Whole number with thousands separators, e.g. "12,000".</summary>
        public static string N0(long v) => v.ToString("N0", Inv);

        /// <summary>Rounded integer, e.g. "67".</summary>
        public static string Int(float v) => Mathf.RoundToInt(v).ToString(Inv);

        /// <summary>Probability 0-1 as a whole percent, e.g. "45%".</summary>
        public static string Pct(float p) => Mathf.RoundToInt(p * 100f).ToString(Inv) + "%";

        /// <summary>Signed yuan delta.</summary>
        public static string YuanDelta(long v) => (v > 0 ? "+" : "") + Yuan(v);

        /// <summary>Colour of a delta (positive good unless <paramref name="highBad"/>).</summary>
        public static Color DeltaColor(float v, bool highBad = false)
        {
            if (System.Math.Abs(v) < 0.05f) return TextDim;
            return (v > 0) != highBad ? Good : Bad;
        }

        /// <summary>A flexible spacer.</summary>
        public static VisualElement Spacer() { var s = new VisualElement(); s.style.flexGrow = 1; return s; }

        /// <summary>Colour for a 0-100 value where high is good.</summary>
        public static Color Scale(float v) => v >= 66f ? Good : v >= 40f ? Warn : Bad;
    }
}
