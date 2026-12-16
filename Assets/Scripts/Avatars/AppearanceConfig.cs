using System;
using System.Collections.Generic;
using UnityEngine;

namespace EsportsManager.Avatars
{
    /// <summary>
    /// Tuning and pixel data of the appearance system (design/gdd/appearance.md), loaded from appearance_config.json.
    /// Field names mirror the JSON (JsonUtility). Call <see cref="FromJson"/>; it validates and builds the lookups.
    /// </summary>
    [Serializable]
    public sealed class AppearanceConfig
    {
        /// <summary>F1 mapping constants.</summary>
        public Mapping mapping = new Mapping();
        /// <summary>F2 search limits.</summary>
        public Generation generation = new Generation();
        /// <summary>Surgery rules (F3, minimum age).</summary>
        public Surgery surgery = new Surgery();
        /// <summary>Fee of every kit change after the first, yuan.</summary>
        public long kit_change_fee;
        /// <summary>The ten slots in draw-independent order.</summary>
        public Slot[] slots = new Slot[0];
        /// <summary>Pair rules of F1.</summary>
        public HarmonyRule[] harmony = new HarmonyRule[0];
        /// <summary>Kit options.</summary>
        public KitOptions kit = new KitOptions();

        /// <summary>F1: A = clamp(b0 + b1 x (weighted part score + clamped harmony), 0, 100).</summary>
        [Serializable] public sealed class Mapping { public float b0, b1, harmony_min, harmony_max; }
        /// <summary>F2: target tolerance, descent rounds per start, restarts.</summary>
        [Serializable] public sealed class Generation { public float tolerance = 1f; public int rounds = 12, restarts = 8; }
        /// <summary>F3 failure chance per surgical procedure; minimum age for surgical procedures.</summary>
        [Serializable] public sealed class Surgery { public float fail_chance; public int min_age; }

        /// <summary>One body part slot and its procedure.</summary>
        [Serializable]
        public sealed class Slot
        {
            /// <summary>Slot id (face, eyes, brows, mouth, hair, hair_color, complexion, skin, eye_color, blush).</summary>
            public string id;
            /// <summary>Display name.</summary>
            public string name;
            /// <summary>F1 weight (0 = not scored).</summary>
            public float weight;
            /// <summary>Procedure display name.</summary>
            public string procedure;
            /// <summary>Procedure price, yuan.</summary>
            public long price;
            /// <summary>True for a real operation: can fail (F3), needs min_age.</summary>
            public bool surgical;
            /// <summary>False when the slot can never be changed (skin tone).</summary>
            public bool changeable;
            /// <summary>The options of this slot.</summary>
            public Option[] options = new Option[0];

            /// <summary>True when the slot counts in F1.</summary>
            public bool Scored => weight > 0f;

            /// <summary>The option with this id, or null.</summary>
            public Option Find(string optionId)
            {
                foreach (var o in options) if (o.id == optionId) return o;
                return null;
            }
        }

        /// <summary>One look of a slot.</summary>
        [Serializable]
        public sealed class Option
        {
            /// <summary>Option id, unique within the slot.</summary>
            public string id;
            /// <summary>Display name.</summary>
            public string name;
            /// <summary>Part score 0-100 (scored slots only).</summary>
            public float score;
            /// <summary>Relative weight of the random start (F2) and of unscored slots.</summary>
            public float gen_weight = 1f;
            /// <summary>Face: half widths per row from the face top.</summary>
            public int[] widths = new int[0];
            /// <summary>Hair: full-width rows, h = front hair, b = back hair.</summary>
            public string[] rows = new string[0];
            /// <summary>Eyes, brows, mouth, complexion: pixel stamps.</summary>
            public Stamp[] stamps = new Stamp[0];
            /// <summary>Colour slots: hex colour (empty = none, e.g. no blush).</summary>
            public string hex = "";
        }

        /// <summary>A small pixel pattern at (x, y); mirrored copy on the other half of the face when <see cref="mirror"/>.</summary>
        [Serializable]
        public sealed class Stamp { public int x, y; public bool mirror; public string[] rows = new string[0]; }

        /// <summary>Pair rule: "slot:option" a and b both present adds delta.</summary>
        [Serializable] public sealed class HarmonyRule { public string a, b; public float delta; }

        /// <summary>Kit choices.</summary>
        [Serializable]
        public sealed class KitOptions
        {
            /// <summary>Cuts (tee, jacket, polo, racing).</summary>
            public NamedId[] cuts = new NamedId[0];
            /// <summary>Patterns.</summary>
            public NamedId[] patterns = new NamedId[0];
            /// <summary>Colour palette.</summary>
            public NamedId[] colors = new NamedId[0];
        }

        /// <summary>Id, display name and (colours) hex.</summary>
        [Serializable] public sealed class NamedId { public string id, name, hex; }

        [NonSerialized] private Dictionary<string, Slot> _slots;

        /// <summary>The slot with this id; throws for an unknown id.</summary>
        public Slot GetSlot(string id)
        {
            if (_slots == null) Index();
            if (!_slots.TryGetValue(id, out var s)) throw new ArgumentException("Unknown appearance slot: " + id, nameof(id));
            return s;
        }

        /// <summary>Parses and validates the JSON.</summary>
        /// <exception cref="InvalidOperationException">Missing slot, bad option, bad rule or bad numbers.</exception>
        public static AppearanceConfig FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new ArgumentException("Empty appearance config.", nameof(json));
            var c = JsonUtility.FromJson<AppearanceConfig>(json);
            c.Validate();
            return c;
        }

        /// <summary>Checks the config; throws <see cref="InvalidOperationException"/> on the first problem.</summary>
        public void Validate()
        {
            Index();
            foreach (var id in AppearanceSlots.All)
                if (!_slots.ContainsKey(id)) throw Fail("missing slot " + id);
            float wsum = 0f;
            foreach (var s in slots)
            {
                if (s.options == null || s.options.Length == 0) throw Fail("slot " + s.id + " has no options");
                if (s.weight < 0f || s.price < 0) throw Fail("slot " + s.id + " has a negative weight or price");
                wsum += s.weight;
                var ids = new HashSet<string>();
                foreach (var o in s.options)
                {
                    if (string.IsNullOrEmpty(o.id) || !ids.Add(o.id)) throw Fail("slot " + s.id + " has an empty or duplicate option id");
                    if (s.Scored && (o.score < 0f || o.score > 100f)) throw Fail(s.id + ":" + o.id + " score outside 0-100");
                    if (o.gen_weight < 0f) throw Fail(s.id + ":" + o.id + " negative gen_weight");
                    if (o.rows != null)
                        foreach (var r in o.rows)
                            if (r.Length != AvatarRenderer.Width) throw Fail(s.id + ":" + o.id + " hair row length " + r.Length);
                }
            }
            if (Mathf.Abs(wsum - 1f) > 0.001f) throw Fail("scored slot weights must sum to 1 (got " + wsum + ")");
            foreach (var r in harmony)
            {
                CheckRef(r.a); CheckRef(r.b);
            }
            if (mapping.b1 <= 0f || mapping.harmony_min > mapping.harmony_max) throw Fail("bad mapping");
            if (surgery.fail_chance < 0f || surgery.fail_chance > 1f) throw Fail("fail_chance outside 0-1");
            if (generation.rounds < 1 || generation.restarts < 1 || generation.tolerance < 0f) throw Fail("bad generation limits");
            if (kit_change_fee < 0) throw Fail("negative kit_change_fee");
            if (kit.cuts.Length == 0 || kit.patterns.Length == 0 || kit.colors.Length == 0) throw Fail("kit needs cuts, patterns and colours");
        }

        private void CheckRef(string slotOption)
        {
            var parts = slotOption?.Split(':');
            if (parts == null || parts.Length != 2 || !_slots.TryGetValue(parts[0], out var s) || s.Find(parts[1]) == null)
                throw Fail("harmony rule refers to unknown " + slotOption);
        }

        private void Index()
        {
            _slots = new Dictionary<string, Slot>();
            foreach (var s in slots)
            {
                if (string.IsNullOrEmpty(s.id) || _slots.ContainsKey(s.id)) throw Fail("empty or duplicate slot id");
                _slots[s.id] = s;
            }
        }

        private static InvalidOperationException Fail(string msg) => new InvalidOperationException("appearance_config: " + msg);
    }

    /// <summary>Slot ids (appearance_config.json).</summary>
    public static class AppearanceSlots
    {
        /// <summary>Slot ids.</summary>
        public const string Face = "face", Eyes = "eyes", Brows = "brows", Mouth = "mouth", Hair = "hair", HairColor = "hair_color",
            Complexion = "complexion", Skin = "skin", EyeColor = "eye_color", Blush = "blush";

        /// <summary>Every slot, in the order the UI lists them.</summary>
        public static readonly string[] All = { Face, Eyes, Brows, Mouth, Hair, HairColor, Complexion, Skin, EyeColor, Blush };
    }
}
