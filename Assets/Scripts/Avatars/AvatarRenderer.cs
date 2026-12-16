using System;
using System.Collections.Generic;
using UnityEngine;

namespace EsportsManager.Avatars
{
    /// <summary>
    /// Composes the 24 x 29 pixel portrait (prototypes/pixel-avatar, design/gdd/appearance.md) from an appearance and a kit.
    /// Pure: returns a row-major pixel array with row 0 at the TOP (transparent = alpha 0); the UI flips it into a texture.
    /// Draw order: back hair, kit, face, complexion, eyes, brows, blush, mouth, front hair, outline.
    /// </summary>
    public sealed class AvatarRenderer
    {
        /// <summary>Portrait width in pixels.</summary>
        public const int Width = 24;
        /// <summary>Portrait height in pixels.</summary>
        public const int Height = 29;
        private const int TopMargin = 1, FaceTop = 2, EyeRow = 11;

        private static readonly Color32 Outline = new Color32(28, 22, 34, 255);
        private static readonly Color32 White = new Color32(240, 240, 236, 255);
        private static readonly Color32 Lip = new Color32(120, 50, 50, 255);
        private static readonly Color32 MouthIn = new Color32(200, 70, 80, 255);
        private static readonly Color32 Dark = new Color32(10, 8, 20, 255);
        private static readonly Color32 Light = new Color32(255, 255, 255, 255);
        private static readonly Color32 ShadowTint = new Color32(150, 80, 70, 255);

        private enum Kind : byte { None, Hair, Face, Body }

        private readonly AppearanceConfig _cfg;
        private readonly Color32[] _px = new Color32[Width * Height];
        private readonly Kind[] _kind = new Kind[Width * Height];

        /// <summary>Creates a renderer for a validated config.</summary>
        public AvatarRenderer(AppearanceConfig config) { _cfg = config ?? throw new ArgumentNullException(nameof(config)); }

        /// <summary>Renders a portrait; <paramref name="kit"/> null = the free agents' grey tee.</summary>
        public Color32[] Render(Appearance a, Kit kit)
        {
            Array.Clear(_px, 0, _px.Length);
            Array.Clear(_kind, 0, _kind.Length);
            kit = kit ?? Kit.FreeAgent();
            var hair = Opt(AppearanceSlots.Hair, a);
            var hairColor = Hex(Opt(AppearanceSlots.HairColor, a).hex);
            var faceOpt = Opt(AppearanceSlots.Face, a);
            var skin = Hex(Opt(AppearanceSlots.Skin, a).hex);
            var skinShadow = Mix(skin, ShadowTint, 0.22f);

            DrawHair(hair, hairColor, 'b');
            int bottom = FaceTop + faceOpt.widths.Length;
            DrawBody(kit, skin, skinShadow, bottom);
            DrawFace(faceOpt, hair, skin, skinShadow, bottom);

            var eyeOpt = Opt(AppearanceSlots.Eyes, a);
            var iris = Hex(Opt(AppearanceSlots.EyeColor, a).hex);
            var hairDark = Mix(hairColor, Dark, 0.38f);
            Stamps(Opt(AppearanceSlots.Complexion, a).stamps, 0, c => c == 'g' ? Mix(skin, Light, 0.55f)
                : c == 'f' ? Mix(skin, new Color32(120, 70, 40, 255), 0.45f)
                : c == 's' ? Mix(skin, new Color32(90, 70, 110, 255), 0.35f)
                : c == 'p' ? new Color32(214, 84, 84, 255) : (Color32?)null);
            Stamps(eyeOpt.stamps, 0, c => c == 'd' ? Outline : c == 'i' ? iris : c == 'j' ? Mix(iris, Outline, 0.4f)
                : c == 'w' ? new Color32(255, 255, 255, 255) : (Color32?)null);
            int browShift = eyeOpt.stamps.Length > 0 ? Math.Min(0, eyeOpt.stamps[0].y - EyeRow) : 0;
            Stamps(Opt(AppearanceSlots.Brows, a).stamps, browShift, c => c == 'd' ? hairDark : (Color32?)null);
            var blush = Opt(AppearanceSlots.Blush, a);
            if (!string.IsNullOrEmpty(blush.hex))
            {
                var bc = Hex(blush.hex);
                foreach (int x in new[] { 6, 7, 16, 17 }) Set(x, EyeRow + 2, bc);
            }
            Stamps(Opt(AppearanceSlots.Mouth, a).stamps, 0, c => c == 'd' ? Lip : c == 'r' ? MouthIn : (Color32?)null);
            DrawHair(hair, hairColor, 'h');
            DrawOutline();
            return (Color32[])_px.Clone();
        }

        private AppearanceConfig.Option Opt(string slot, Appearance a) =>
            _cfg.GetSlot(slot).Find(a[slot]) ?? throw new ArgumentException("Appearance has no valid " + slot);

        private void Set(int x, int y, Color32 c, Kind kind = Kind.None)
        {
            y += TopMargin;
            if (x < 0 || x >= Width || y < 0 || y >= Height) return;
            int i = y * Width + x;
            _px[i] = c;
            if (kind != Kind.None) _kind[i] = kind;
        }

        private void DrawHair(AppearanceConfig.Option hair, Color32 baseColor, char layer)
        {
            var light = Mix(baseColor, Light, 0.28f);
            var dark = Mix(baseColor, Dark, 0.38f);
            var half = Mix(baseColor, dark, 0.5f);
            bool At(int x, int y) => y >= 0 && y < hair.rows.Length && x >= 0 && x < Width && hair.rows[y][x] == layer;
            for (int y = 0; y < hair.rows.Length; y++)
                for (int x = 0; x < Width; x++)
                {
                    if (!At(x, y)) continue;
                    Color32 c = baseColor;
                    if (!At(x, y + 1)) c = dark;
                    else if (!At(x, y - 1) && x <= 13) c = light;
                    else if (y == 4 && x >= 6 && x <= 9) c = light;
                    else if (layer == 'b' || x >= 18) c = half;
                    Set(x, y, c, Kind.Hair);
                }
        }

        private void DrawFace(AppearanceConfig.Option face, AppearanceConfig.Option hair, Color32 skin, Color32 shadow, int bottom)
        {
            bool Front(int x, int y) => y >= 0 && y < hair.rows.Length && hair.rows[y][x] == 'h';
            bool In(int x, int y)
            {
                int i = y - FaceTop;
                if (i < 0 || i >= face.widths.Length) return false;
                int hw = face.widths[i];
                return x >= 12 - hw && x < 12 + hw;
            }
            for (int i = 0; i < face.widths.Length; i++)
            {
                int y = FaceTop + i, hw = face.widths[i];
                for (int x = 12 - hw; x < 12 + hw; x++)
                    Set(x, y, Front(x, y - 1) || x >= 18 || !In(x, y + 1) ? shadow : skin, Kind.Face);
            }
            int ehw = face.widths[EyeRow - FaceTop];
            for (int y = EyeRow; y <= EyeRow + 1; y++)
            {
                Set(12 - ehw - 1, y, skin, Kind.Face);
                Set(11 + ehw + 1, y, shadow, Kind.Face);
            }
            for (int x = 10; x <= 13; x++) Set(x, bottom, shadow, Kind.Face);
        }

        private void Stamps(AppearanceConfig.Stamp[] stamps, int dy, Func<char, Color32?> color)
        {
            foreach (var s in stamps)
            {
                int w = 0;
                foreach (var r in s.rows) w = Math.Max(w, r.Length);
                for (int ry = 0; ry < s.rows.Length; ry++)
                    for (int rx = 0; rx < s.rows[ry].Length; rx++)
                    {
                        var c = color(s.rows[ry][rx]);
                        if (c == null) continue;
                        Set(s.x + rx, s.y + ry + dy, c.Value);
                        if (s.mirror) Set(Width - s.x - w + (w - 1 - rx), s.y + ry + dy, c.Value);
                    }
            }
        }

        private void DrawBody(Kit kit, Color32 skin, Color32 skinShadow, int top)
        {
            var main = KitColor(kit.Primary);
            var sub = KitColor(kit.Secondary);
            var trim = main.r + main.g + main.b < 600 ? White : sub;
            int y1 = top + 1, last = Height - TopMargin - 1;
            bool shortSleeve = kit.Cut == "tee" || kit.Cut == "polo";
            int cuffY = shortSleeve ? y1 + 4 : last;
            int[] widths = { 5, 6, 7, 7, 7, 7, 7, 7, 7, 7 };
            for (int i = 0; i < widths.Length && y1 + i <= last; i++)
            {
                int y = y1 + i, hw = widths[i];
                for (int x = 12 - hw; x < 12 + hw; x++)
                {
                    var c = main;
                    bool isSkin = false;
                    bool arm = y >= y1 + 2 && (x <= 7 || x >= 16);
                    if (arm)
                    {
                        if (kit.Pattern == "shoulders") c = sub;
                        if (x == 7 || x == 16) c = Mix(c, Dark, 0.45f);
                        else if (shortSleeve && y > cuffY) { c = x <= 7 ? skin : skinShadow; isSkin = true; }
                        else if (y == cuffY) c = trim;
                    }
                    else if (kit.Pattern == "vstripes" && (x == 9 || x == 14)) c = sub;
                    else if (kit.Pattern == "hstripes" && (y == y1 + 4 || y == y1 + 6)) c = sub;
                    else if (kit.Pattern == "shoulders" && y <= y1 + 1) c = sub;
                    else if (kit.Pattern == "chevron" && x >= 8 && x <= 15 && Math.Abs(x - 11.5f) - 0.5f == 4 - (y - y1)) c = sub;
                    if (!isSkin && x >= 17) c = Mix(c, Dark, 0.22f);
                    else if (!isSkin && x <= 5) c = Mix(c, Light, 0.12f);
                    Set(x, y, c, Kind.Body);
                }
            }
            var dark = Mix(main, Dark, 0.3f);
            void Logo() { foreach (var (x, y) in new[] { (8, y1 + 3), (9, y1 + 3), (8, y1 + 4), (9, y1 + 4) }) Set(x, y, kit.Secondary != kit.Primary ? sub : White); }
            switch (kit.Cut)
            {
                case "tee":
                    Set(10, y1, trim); Set(13, y1, trim);
                    for (int x = 11; x <= 12; x++) { Set(x, y1, skinShadow); Set(x, y1 + 1, trim); }
                    Logo();
                    break;
                case "polo":
                    foreach (var (x, y) in new[] { (9, y1), (10, y1), (10, y1 + 1), (13, y1), (14, y1), (13, y1 + 1) }) Set(x, y, trim);
                    Set(11, y1, skinShadow); Set(12, y1, skinShadow);
                    for (int y = y1 + 1; y <= y1 + 3; y++) { Set(11, y, dark); Set(12, y, dark); }
                    Set(11, y1 + 2, White);
                    Logo();
                    break;
                case "jacket":
                    foreach (int x in new[] { 8, 9, 14, 15 }) Set(x, y1 - 1, Mix(sub, Dark, 0.15f), Kind.Body);
                    for (int y = y1; y <= last; y++) { Set(11, y, White); Set(12, y, White); Set(10, y, trim); Set(13, y, trim); }
                    Set(11, y1, skinShadow); Set(12, y1, skinShadow);
                    foreach (int x in new[] { 8, 9, 14, 15 }) Set(x, y1 + 6, Mix(main, Dark, 0.35f));
                    Logo();
                    break;
                case "racing":
                    for (int x = 9; x <= 14; x++) { Set(x, y1 - 1, sub, Kind.Body); Set(x, y1, sub); }
                    for (int y = y1 + 2; y <= last; y++) { Set(6, y, sub); Set(17, y, sub); }
                    for (int x = 8; x <= 15; x++) Set(x, y1 + 7, sub);
                    Set(13, y1 + 2, White); Set(14, y1 + 2, White);
                    var badge = new Color32(240, 196, 60, 255);
                    Set(9, y1 + 2, badge); Set(9, y1 + 4, badge); Set(10, y1 + 4, badge);
                    Set(13, y1 + 4, White); Set(14, y1 + 4, new Color32(220, 60, 60, 255));
                    break;
            }
        }

        private void DrawOutline()
        {
            var edge = new List<int>();
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    if (_px[y * Width + x].a != 0) continue;
                    if ((x > 0 && _px[y * Width + x - 1].a != 0) || (x < Width - 1 && _px[y * Width + x + 1].a != 0)
                        || (y > 0 && _px[(y - 1) * Width + x].a != 0) || (y < Height - 1 && _px[(y + 1) * Width + x].a != 0))
                        edge.Add(y * Width + x);
                }
            foreach (int i in edge) _px[i] = Outline;
            for (int y = 0; y < Height - 1; y++)
                for (int x = 0; x < Width; x++)
                    if (_kind[y * Width + x] == Kind.Face && _kind[(y + 1) * Width + x] == Kind.Body) _px[(y + 1) * Width + x] = Outline;
        }

        private Color32 KitColor(string id)
        {
            foreach (var c in _cfg.kit.colors) if (c.id == id) return Hex(c.hex);
            throw new ArgumentException("Unknown kit colour: " + id, nameof(id));
        }

        /// <summary>Parses "#RRGGBB" (alpha 255).</summary>
        public static Color32 Hex(string hex)
        {
            var s = hex.TrimStart('#');
            return new Color32(Convert.ToByte(s.Substring(0, 2), 16), Convert.ToByte(s.Substring(2, 2), 16), Convert.ToByte(s.Substring(4, 2), 16), 255);
        }

        private static Color32 Mix(Color32 a, Color32 b, float t) =>
            new Color32((byte)Math.Round(a.r + (b.r - a.r) * t), (byte)Math.Round(a.g + (b.g - a.g) * t), (byte)Math.Round(a.b + (b.b - a.b) * t), 255);
    }
}
