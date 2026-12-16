using System;
using System.Collections.Generic;
using EsportsManager.Players;

namespace EsportsManager.Teams
{
    /// <summary>Fan-shipped pair status (design/gdd/relationships.md 3.4).</summary>
    public enum CpKind
    {
        /// <summary>Not a CP.</summary>
        None = 0,
        /// <summary>甜系 "大势 CP".</summary>
        Sweet = 1,
        /// <summary>相爱相杀 (rivals shipped by the fans).</summary>
        Rival = 2,
    }

    /// <summary>Relationship tier of a pair (design/gdd/relationships.md 3.2).</summary>
    public enum RelationTier
    {
        /// <summary>死对头, R &lt;= feud.</summary>
        Feud,
        /// <summary>不和, R &lt;= bad.</summary>
        Bad,
        /// <summary>普通.</summary>
        Neutral,
        /// <summary>合拍, R &gt;= good.</summary>
        Good,
        /// <summary>挚友, R &gt;= best.</summary>
        Best,
    }

    /// <summary>A CP broken up because one of the two left the team; resolved by the next segment's trigger events.</summary>
    public readonly struct CpSplit
    {
        /// <summary>The player who stayed.</summary>
        public readonly long RemainingId;
        /// <summary>The player who left.</summary>
        public readonly long DepartedId;
        /// <summary>Name of the player who left, kept for the text (he may have retired).</summary>
        public readonly string DepartedName;

        /// <summary>Creates a record.</summary>
        public CpSplit(long remaining, long departed, string departedName)
        {
            RemainingId = remaining; DepartedId = departed; DepartedName = departedName ?? "";
        }
    }

    /// <summary>
    /// Pair relationships and CPs (design/gdd/relationships.md). R(i,j) in [-100, 100] per pair of rostered players, order-independent.
    /// An unrecorded pair reads as R0 (F1): round(r0_scale x H + jitter), jitter hashed from the two ids, so no random stream is
    /// touched. The segment drift (F2) and win gains (F3) run inside <see cref="SettleSegment"/> / <see cref="AddWinFamiliarity"/>.
    /// Nothing here feeds a formula: relationships act only through events.
    /// </summary>
    public sealed partial class Team
    {
        private readonly Dictionary<PairKey, float> _relations = new Dictionary<PairKey, float>();
        private readonly Dictionary<PairKey, CpKind> _cps = new Dictionary<PairKey, CpKind>();
        private readonly List<CpSplit> _cpSplits = new List<CpSplit>();

        /// <summary>Relationship R(a, b) in [-100, 100] (R0 when unrecorded; 0 without a relationship config).</summary>
        public float GetRelationship(Player a, Player b)
        {
            if (a == null) throw new ArgumentNullException(nameof(a));
            if (b == null) throw new ArgumentNullException(nameof(b));
            return _relations.TryGetValue(new PairKey(a.Id, b.Id), out var r) ? r : StartingRelationship(a, b);
        }

        /// <summary>Adds <paramref name="delta"/> to R(a, b), clamped to [-100, 100]. No-op without a relationship config.</summary>
        public void AddRelationship(Player a, Player b, float delta)
        {
            if (_config.relationship == null || a == null || b == null || a.Id == b.Id) return;
            float v = GetRelationship(a, b) + delta;
            _relations[new PairKey(a.Id, b.Id)] = v < -100f ? -100f : (v > 100f ? 100f : v);
        }

        /// <summary>F1: R0 = clamp(round(r0_scale x H + jitter), -100, 100); 0 without a relationship config.</summary>
        public float StartingRelationship(Player a, Player b)
        {
            var rc = _config.relationship;
            if (rc == null) return 0f;
            var key = new PairKey(a.Id, b.Id);
            float v = (float)Math.Round(rc.r0Scale * a.CompatibilityWith(b) + Jitter(key.Lo, key.Hi, rc.r0Jitter), MidpointRounding.AwayFromZero);
            return v < -100f ? -100f : (v > 100f ? 100f : v);
        }

        /// <summary>Tier of R(a, b).</summary>
        public RelationTier TierOf(Player a, Player b) => Tier(GetRelationship(a, b));

        /// <summary>Tier of a relationship value under this team's config (neutral without one).</summary>
        public RelationTier Tier(float r)
        {
            var rc = _config.relationship;
            if (rc == null) return RelationTier.Neutral;
            if (r <= rc.feud) return RelationTier.Feud;
            if (r <= rc.bad) return RelationTier.Bad;
            if (r >= rc.best) return RelationTier.Best;
            if (r >= rc.good) return RelationTier.Good;
            return RelationTier.Neutral;
        }

        /// <summary>CP status of a pair.</summary>
        public CpKind GetCp(Player a, Player b)
        {
            if (a == null || b == null) return CpKind.None;
            return _cps.TryGetValue(new PairKey(a.Id, b.Id), out var k) ? k : CpKind.None;
        }

        /// <summary>Sets (or with <see cref="CpKind.None"/> ends) the CP status of two rostered players.</summary>
        public void SetCp(Player a, Player b, CpKind kind)
        {
            if (a == null || b == null || a.Id == b.Id) return;
            var key = new PairKey(a.Id, b.Id);
            if (kind == CpKind.None) _cps.Remove(key); else _cps[key] = kind;
        }

        /// <summary>Number of CPs on the team.</summary>
        public int CpCount => _cps.Count;

        /// <summary>CPs broken up by departures since the last <see cref="ClearCpSplits"/>.</summary>
        public IReadOnlyList<CpSplit> PendingCpSplits => _cpSplits;

        /// <summary>Forgets the pending CP splits (after their trigger events ran).</summary>
        public void ClearCpSplits() => _cpSplits.Clear();

        // Removes every relationship and CP of a departing player; a CP leaves a split record for the partner.
        private void ForgetRelationships(Player gone)
        {
            foreach (var key in new List<PairKey>(_relations.Keys))
                if (key.Lo == gone.Id || key.Hi == gone.Id) _relations.Remove(key);
            foreach (var key in new List<PairKey>(_cps.Keys))
            {
                if (key.Lo != gone.Id && key.Hi != gone.Id) continue;
                _cps.Remove(key);
                _cpSplits.Add(new CpSplit(key.Lo == gone.Id ? key.Hi : key.Lo, gone.Id, gone.Name));
            }
            _cpSplits.RemoveAll(s => s.RemainingId == gone.Id);
        }

        // F2 + F3 for the segment: starter pairs drift by d_compat x H; won series add d_win per pair that played together.
        private void SettleRelationships(List<Player> starters, int wins, IReadOnlyList<IReadOnlyList<long>> winningLineups)
        {
            var rc = _config.relationship;
            if (rc == null) return;
            for (int i = 0; i < starters.Count; i++)
                for (int j = i + 1; j < starters.Count; j++)
                {
                    float d = rc.dCompat * starters[i].CompatibilityWith(starters[j]);
                    if (winningLineups == null) d += rc.dWin * wins;
                    AddRelationship(starters[i], starters[j], d);
                }
            if (winningLineups != null) AddWinRelationships(winningLineups);
        }

        // F3 for event series: + d_win per won series to every rostered pair inside each lineup.
        private void AddWinRelationships(IReadOnlyList<IReadOnlyList<long>> lineups)
        {
            var rc = _config.relationship;
            if (rc == null) return;
            foreach (var lineup in lineups)
                for (int i = 0; i < lineup.Count; i++)
                    for (int j = i + 1; j < lineup.Count; j++)
                    {
                        if (lineup[i] == lineup[j]) continue;
                        var a = Rostered(lineup[i]); var b = Rostered(lineup[j]);
                        if (a != null && b != null) AddRelationship(a, b, rc.dWin);
                    }
        }

        private Player Rostered(long id)
        {
            foreach (var p in _roster) if (p.Id == id) return p;
            return null;
        }

        // Whole number in [-range, range] from the two ids (SplitMix64 finaliser); stable across runs and platforms.
        private static int Jitter(long lo, long hi, int range)
        {
            if (range <= 0) return 0;
            unchecked
            {
                ulong z = (ulong)lo * 0x9E3779B97F4A7C15UL + (ulong)hi;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return (int)(z % (ulong)(2 * range + 1)) - range;
            }
        }
    }
}
