using System;
using System.Collections.Generic;
using EsportsManager.Players;
using UnityEngine;

namespace EsportsManager.Events
{
    /// <summary>
    /// Event texts by key (Assets/Data/event_text_zh.json, Story 006). Strictly checked like the configs: {"texts":[{"key","text"}]},
    /// keys unique and non-empty. Placeholders {player} / {partner} are filled by the UI.
    /// <para>Variants (design/gdd/relationships.md 3.1): <c>K@trait</c> / <c>K@trait.N</c> are used when the subject has the trait;
    /// <c>K.N</c> are extra generic versions of <c>K</c>. <see cref="Pick"/> chooses one deterministically from the instance serial.</para>
    /// </summary>
    public sealed class EventTextTable
    {
        private readonly Dictionary<string, string> _texts;

        // base key -> trait ("" = generic) -> keys in table order
        private readonly Dictionary<string, Dictionary<string, List<string>>> _variants = new Dictionary<string, Dictionary<string, List<string>>>();

        private EventTextTable(Dictionary<string, string> texts, List<string> order)
        {
            _texts = texts;
            foreach (var key in order)
            {
                if (!ParseVariant(key, out string b, out string trait)) continue;
                if (!_variants.TryGetValue(b, out var byTrait)) _variants[b] = byTrait = new Dictionary<string, List<string>>();
                if (!byTrait.TryGetValue(trait, out var list)) byTrait[trait] = list = new List<string>();
                list.Add(key);
            }
        }

        /// <summary>
        /// The key to show for <paramref name="key"/> (relationships.md 3.1): a variant for one of the subjects' traits when the
        /// table has any (each trait counted once), else <paramref name="key"/> or one of its <c>K.N</c> versions. The choice is a
        /// pure function of the serial, so one instance always shows the same text. Unknown keys come back unchanged.
        /// </summary>
        public string Pick(string key, IReadOnlyList<string> traits, IReadOnlyList<string> partnerTraits, int serial)
        {
            if (key == null || !_variants.TryGetValue(key, out var byTrait)) return key;
            var cands = new List<string>();
            var seen = new HashSet<string>();
            AddTraitVariants(byTrait, traits, seen, cands);
            AddTraitVariants(byTrait, partnerTraits, seen, cands);
            if (cands.Count == 0)
            {
                cands.Add(key);
                if (byTrait.TryGetValue("", out var generic)) cands.AddRange(generic);
            }
            return cands[(int)(Mix((uint)serial) % (uint)cands.Count)];
        }

        /// <summary>Variant keys (<c>K@trait</c>, <c>K.N</c>) whose base key is missing, or whose trait is unknown.</summary>
        public List<string> BadVariantKeys(PlayerConfig players)
        {
            var bad = new List<string>();
            foreach (var kv in _variants)
                foreach (var t in kv.Value)
                {
                    bool ok = Has(kv.Key) && (t.Key.Length == 0 || players == null || players.FindTraitGroup(t.Key) >= 0);
                    if (!ok) bad.AddRange(t.Value);
                }
            return bad;
        }

        private static void AddTraitVariants(Dictionary<string, List<string>> byTrait, IReadOnlyList<string> traits, HashSet<string> seen, List<string> cands)
        {
            if (traits == null) return;
            foreach (var t in traits)
                if (!string.IsNullOrEmpty(t) && seen.Add(t) && byTrait.TryGetValue(t, out var list)) cands.AddRange(list);
        }

        // "K@trait" / "K@trait.N" -> (K, trait); "K.N" (N digits) -> (K, ""); anything else is not a variant.
        private static bool ParseVariant(string key, out string b, out string trait)
        {
            b = null; trait = null;
            int at = key.IndexOf('@');
            if (at > 0)
            {
                b = key.Substring(0, at);
                string rest = key.Substring(at + 1);
                trait = StripNumber(rest, out _);
                return trait.Length > 0;
            }
            string stem = StripNumber(key, out bool numbered);
            if (!numbered) return false;
            b = stem; trait = "";
            return true;
        }

        // "x.12" -> "x" (numbered); otherwise the text unchanged.
        private static string StripNumber(string s, out bool numbered)
        {
            numbered = false;
            int dot = s.LastIndexOf('.');
            if (dot <= 0 || dot == s.Length - 1) return s;
            for (int i = dot + 1; i < s.Length; i++) if (s[i] < '0' || s[i] > '9') return s;
            numbered = true;
            return s.Substring(0, dot);
        }

        private static uint Mix(uint x)
        {
            unchecked
            {
                x ^= x >> 16; x *= 0x7feb352dU; x ^= x >> 15; x *= 0x846ca68bU; x ^= x >> 16;
                return x;
            }
        }

        /// <summary>Number of entries.</summary>
        public int Count => _texts.Count;

        /// <summary>Text of a key, or the key itself in brackets when missing (visible, never throws).</summary>
        public string Get(string key) => key != null && _texts.TryGetValue(key, out var t) ? t : "[" + key + "]";

        /// <summary>True when the key exists.</summary>
        public bool Has(string key) => key != null && _texts.ContainsKey(key);

        /// <summary>Every key the config uses (titles, texts, option labels) that this table lacks, in config order.</summary>
        public List<string> MissingKeys(EventConfig config)
        {
            var missing = new List<string>();
            foreach (var e in config.events)
            {
                if (!Has(e.titleKey)) missing.Add(e.titleKey);
                if (!Has(e.textKey)) missing.Add(e.textKey);
                foreach (var o in e.options) if (!Has(o.labelKey)) missing.Add(o.labelKey);
            }
            return missing;
        }

        /// <summary>Parses the table; malformed shape, empty or duplicate keys throw <see cref="InvalidOperationException"/>.</summary>
        public static EventTextTable FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new InvalidOperationException("EventTextTable: JSON text is empty.");
            JsonShapeChecker.Check(json, typeof(TableDto), "EventTextTable");
            var dto = JsonUtility.FromJson<TableDto>(json);
            var map = new Dictionary<string, string>();
            var order = new List<string>();
            for (int i = 0; i < dto.texts.Length; i++)
            {
                var e = dto.texts[i];
                if (string.IsNullOrEmpty(e.key)) throw new InvalidOperationException("EventTextTable: texts[" + i + "].key is empty.");
                if (map.ContainsKey(e.key)) throw new InvalidOperationException("EventTextTable: texts[" + i + "].key '" + e.key + "' is duplicated.");
                map[e.key] = e.text ?? "";
                order.Add(e.key);
            }
            return new EventTextTable(map, order);
        }

        [Serializable] private class EntryDto { public string key; public string text; }
        [Serializable] private class TableDto { public EntryDto[] texts; }
    }
}
