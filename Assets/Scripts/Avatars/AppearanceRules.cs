using System;
using System.Collections.Generic;
using EsportsManager.Players;

namespace EsportsManager.Avatars
{
    /// <summary>One line of a surgery quote: a changed slot and its procedure.</summary>
    public sealed class SurgeryLine
    {
        /// <summary>Slot id.</summary>
        public string Slot;
        /// <summary>Procedure display name.</summary>
        public string Procedure;
        /// <summary>Price, yuan.</summary>
        public long Price;
        /// <summary>True for a real operation (can fail).</summary>
        public bool Surgical;
    }

    /// <summary>A quote: the changed slots, total price and predicted F1 scores.</summary>
    public sealed class SurgeryQuote
    {
        /// <summary>One line per changed slot.</summary>
        public List<SurgeryLine> Lines = new List<SurgeryLine>();
        /// <summary>Sum of the line prices, yuan.</summary>
        public long Total;
        /// <summary>F1 of the current appearance.</summary>
        public float ScoreBefore;
        /// <summary>F1 of the target appearance (if nothing fails).</summary>
        public float ScoreAfter;
        /// <summary>True when any line is a surgical procedure.</summary>
        public bool AnySurgical => Lines.Exists(l => l.Surgical);
    }

    /// <summary>Result of a performed surgery.</summary>
    public sealed class SurgeryResult
    {
        /// <summary>The appearance after the surgery (failed slots differ from the target).</summary>
        public Appearance After;
        /// <summary>Slots whose procedure failed (F3).</summary>
        public List<string> FailedSlots = new List<string>();
        /// <summary>Money paid, yuan.</summary>
        public long Paid;
        /// <summary>Looks before and after (F4).</summary>
        public float LooksBefore, LooksAfter;
    }

    /// <summary>
    /// Pure appearance rules (design/gdd/appearance.md): F1 score, F2 generation for a target looks value, quotes, F3 failure
    /// and F4 looks update. No state; randomness comes from the injected <see cref="IRandomSource"/>.
    /// </summary>
    public sealed class AppearanceRules
    {
        /// <summary>The config in use.</summary>
        public AppearanceConfig Config { get; }

        /// <summary>Creates the rules for a validated config.</summary>
        public AppearanceRules(AppearanceConfig config) { Config = config ?? throw new ArgumentNullException(nameof(config)); }

        /// <summary>F1: appearance score 0-100.</summary>
        public float Score(Appearance a)
        {
            var m = Config.mapping;
            float raw = 0f;
            foreach (var s in Config.slots)
            {
                if (!s.Scored) continue;
                var o = s.Find(a[s.id]) ?? throw new ArgumentException("Appearance has no valid " + s.id);
                raw += s.weight * o.score;
            }
            float h = 0f;
            foreach (var r in Config.harmony) if (Has(a, r.a) && Has(a, r.b)) h += r.delta;
            h = Math.Max(m.harmony_min, Math.Min(m.harmony_max, h));
            return Clamp(m.b0 + m.b1 * (raw + h));
        }

        /// <summary>The harmony rules the appearance meets (for the UI).</summary>
        public List<AppearanceConfig.HarmonyRule> MetRules(Appearance a)
        {
            var list = new List<AppearanceConfig.HarmonyRule>();
            foreach (var r in Config.harmony) if (Has(a, r.a) && Has(a, r.b)) list.Add(r);
            return list;
        }

        private static bool Has(Appearance a, string slotOption)
        {
            int i = slotOption.IndexOf(':');
            return a[slotOption.Substring(0, i)] == slotOption.Substring(i + 1);
        }

        /// <summary>
        /// F2: an appearance whose score is within tolerance of <paramref name="targetLooks"/> when reachable (else the closest
        /// found). Unscored slots are drawn by gen_weight. Deterministic for a given random stream.
        /// </summary>
        public Appearance Generate(float targetLooks, IRandomSource rng)
        {
            var g = Config.generation;
            var a = new Appearance();
            foreach (var s in Config.slots) if (!s.Scored) a[s.id] = Weighted(s, rng).id;
            var scored = new List<AppearanceConfig.Slot>();
            foreach (var s in Config.slots) if (s.Scored) scored.Add(s);

            Appearance best = null;
            float bestErr = float.MaxValue;
            for (int start = 0; start < g.restarts && bestErr > g.tolerance; start++)
            {
                var c = a.Clone();
                foreach (var s in scored) c[s.id] = Weighted(s, rng).id;
                float err = Math.Abs(Score(c) - targetLooks);
                for (int round = 0; round < g.rounds && err > g.tolerance; round++)
                {
                    var s = scored[rng.NextInt(0, scored.Count)];
                    var ties = new List<string>();
                    float local = float.MaxValue;
                    foreach (var o in s.options)
                    {
                        c[s.id] = o.id;
                        float e = Math.Abs(Score(c) - targetLooks);
                        if (e < local - 1e-4f) { local = e; ties.Clear(); ties.Add(o.id); }
                        else if (Math.Abs(e - local) <= 1e-4f) ties.Add(o.id);
                    }
                    c[s.id] = ties[rng.NextInt(0, ties.Count)];
                    err = local;
                }
                if (err < bestErr) { bestErr = err; best = c; }
            }
            return best;
        }

        /// <summary>Quote for changing <paramref name="from"/> into <paramref name="to"/>: one line per changed changeable slot.</summary>
        /// <exception cref="ArgumentException">The target changes a slot that cannot be changed (skin tone).</exception>
        public SurgeryQuote Quote(Appearance from, Appearance to)
        {
            var q = new SurgeryQuote { ScoreBefore = Score(from), ScoreAfter = Score(to) };
            foreach (var s in Config.slots)
            {
                if (from[s.id] == to[s.id]) continue;
                if (!s.changeable) throw new ArgumentException("Slot " + s.id + " cannot be changed.", nameof(to));
                q.Lines.Add(new SurgeryLine { Slot = s.id, Procedure = s.procedure, Price = s.price, Surgical = s.surgical });
                q.Total += s.price;
            }
            return q;
        }

        /// <summary>
        /// Performs the quote on <paramref name="player"/> (F3, F4): each surgical line fails with fail_chance (one draw per surgical
        /// line, slot order); a failed slot becomes a random option scoring below the original (unchanged if none). Sets the
        /// player's appearance and looks. Payment is the caller's job.
        /// </summary>
        public SurgeryResult Perform(Player player, Appearance from, Appearance to, IRandomSource rng)
        {
            var quote = Quote(from, to);
            var after = to.Clone();
            var r = new SurgeryResult { Paid = quote.Total, LooksBefore = player.Looks };
            foreach (var line in quote.Lines)
            {
                if (!line.Surgical) continue;
                if (rng.NextFloat(0f, 1f) >= Config.surgery.fail_chance) continue;
                r.FailedSlots.Add(line.Slot);
                var slot = Config.GetSlot(line.Slot);
                var orig = slot.Find(from[line.Slot]);
                var worse = new List<AppearanceConfig.Option>();
                foreach (var o in slot.options) if (o.score < orig.score) worse.Add(o);
                after[line.Slot] = worse.Count > 0 ? worse[rng.NextInt(0, worse.Count)].id : orig.id;
            }
            player.Looks = player.Looks + Score(after) - quote.ScoreBefore;
            player.Appearance = after;
            r.After = after;
            r.LooksAfter = player.Looks;
            return r;
        }

        /// <summary>A random kit (AI clubs): primary and secondary are different colours.</summary>
        public Kit RandomKit(IRandomSource rng)
        {
            var k = Config.kit;
            int p = rng.NextInt(0, k.colors.Length);
            int s = rng.NextInt(0, k.colors.Length - 1);
            if (s >= p) s++;
            return new Kit
            {
                Cut = k.cuts[rng.NextInt(0, k.cuts.Length)].id,
                Pattern = k.patterns[rng.NextInt(0, k.patterns.Length)].id,
                Primary = k.colors[p].id,
                Secondary = k.colors[s].id,
            };
        }

        private static AppearanceConfig.Option Weighted(AppearanceConfig.Slot s, IRandomSource rng)
        {
            float total = 0f;
            foreach (var o in s.options) total += o.gen_weight;
            float roll = rng.NextFloat(0f, total);
            foreach (var o in s.options)
            {
                roll -= o.gen_weight;
                if (roll <= 0f && o.gen_weight > 0f) return o;
            }
            return s.options[s.options.Length - 1];
        }

        private static float Clamp(float v) => v < 0f ? 0f : v > 100f ? 100f : v;
    }
}
