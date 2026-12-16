using System;
using System.Collections.Generic;

namespace EsportsManager.Avatars
{
    /// <summary>One option id per slot (design/gdd/appearance.md 3.1). A value object: compare with <see cref="SameAs"/>.</summary>
    public sealed class Appearance
    {
        private readonly Dictionary<string, string> _parts = new Dictionary<string, string>();

        /// <summary>The option id of a slot (null when unset).</summary>
        public string this[string slot]
        {
            get => _parts.TryGetValue(slot, out var v) ? v : null;
            set => _parts[slot] = value;
        }

        /// <summary>A copy.</summary>
        public Appearance Clone()
        {
            var a = new Appearance();
            foreach (var kv in _parts) a._parts[kv.Key] = kv.Value;
            return a;
        }

        /// <summary>True when every slot has the same option.</summary>
        public bool SameAs(Appearance other)
        {
            if (other == null) return false;
            foreach (var s in AppearanceSlots.All) if (this[s] != other[s]) return false;
            return true;
        }

        /// <summary>Stable text key ("face=oval;eyes=dot;..."), used as a texture cache key.</summary>
        public string Key()
        {
            var parts = new List<string>();
            foreach (var s in AppearanceSlots.All) parts.Add(s + "=" + this[s]);
            return string.Join(";", parts);
        }
    }

    /// <summary>A club's kit (design/gdd/appearance.md 3.4): cut, pattern, primary and secondary colour ids.</summary>
    public sealed class Kit
    {
        /// <summary>Cut id (tee, jacket, polo, racing).</summary>
        public string Cut;
        /// <summary>Pattern id.</summary>
        public string Pattern;
        /// <summary>Primary colour id.</summary>
        public string Primary;
        /// <summary>Secondary colour id.</summary>
        public string Secondary;

        /// <summary>A copy.</summary>
        public Kit Clone() => new Kit { Cut = Cut, Pattern = Pattern, Primary = Primary, Secondary = Secondary };

        /// <summary>True when all four fields match.</summary>
        public bool SameAs(Kit o) => o != null && o.Cut == Cut && o.Pattern == Pattern && o.Primary == Primary && o.Secondary == Secondary;

        /// <summary>Text key for caches.</summary>
        public string Key() => Cut + "/" + Pattern + "/" + Primary + "/" + Secondary;

        /// <summary>The free agents' plain grey tee.</summary>
        public static Kit FreeAgent() => new Kit { Cut = "tee", Pattern = "solid", Primary = "grey", Secondary = "white" };
    }
}
