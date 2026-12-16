using System.Collections.Generic;
using EsportsManager.Avatars;
using EsportsManager.Players;
using EsportsManager.Session;
using UnityEngine;
using UnityEngine.UIElements;

namespace EsportsManager.UI
{
    /// <summary>
    /// Pixel portraits as UI elements (design/gdd/appearance.md): renders through <see cref="GameSession.RenderPortrait(Appearance, Kit)"/>,
    /// caches one point-filtered texture per appearance + kit, and scales by an integer factor so pixels stay sharp.
    /// </summary>
    public static class Portraits
    {
        private const int MaxCache = 256;
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        /// <summary>Background behind every portrait.</summary>
        public static readonly Color Backdrop = new Color32(118, 178, 230, 255);

        /// <summary>A player's portrait in his club's kit, or null without an appearance config.</summary>
        public static VisualElement Of(GameSession s, Player p, int scale)
        {
            if (s.Appearances == null || p == null) return null;
            return Of(s, s.AppearanceOf(p), s.KitOfPlayer(p), scale);
        }

        /// <summary>A portrait of any appearance and kit, or null without an appearance config.</summary>
        public static VisualElement Of(GameSession s, Appearance a, Kit kit, int scale)
        {
            var tex = Texture(s, a, kit);
            if (tex == null) return null;
            var e = new VisualElement();
            e.style.width = AvatarRenderer.Width * scale;
            e.style.height = AvatarRenderer.Height * scale;
            e.style.flexShrink = 0;
            e.style.backgroundColor = Backdrop;
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = 3;
            e.style.backgroundImage = new StyleBackground(tex);
            return e;
        }

        private static Texture2D Texture(GameSession s, Appearance a, Kit kit)
        {
            string key = a.Key() + "|" + (kit ?? Kit.FreeAgent()).Key();
            if (Cache.TryGetValue(key, out var t) && t != null) return t;
            var px = s.RenderPortrait(a, kit);
            if (px == null) return null;
            if (Cache.Count >= MaxCache)
            {
                foreach (var old in Cache.Values)
                    if (old != null) { if (Application.isPlaying) Object.Destroy(old); else Object.DestroyImmediate(old); }
                Cache.Clear();
            }
            const int w = AvatarRenderer.Width, h = AvatarRenderer.Height;
            var flipped = new Color32[px.Length];
            for (int y = 0; y < h; y++) System.Array.Copy(px, y * w, flipped, (h - 1 - y) * w, w);
            t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(flipped);
            t.Apply(false, false);
            Cache[key] = t;
            return t;
        }
    }
}
