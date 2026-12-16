using System;
using System.Collections.Generic;
using EsportsManager.Players;
using EsportsManager.Teams;

namespace EsportsManager.Session
{
    /// <summary>One pair of the player's roster as the relationship pop-up shows it (design/gdd/relationships.md).</summary>
    public sealed class PairRelationView
    {
        /// <summary>First player (roster order).</summary>
        public Player A;
        /// <summary>Second player.</summary>
        public Player B;
        /// <summary>Relationship R in [-100, 100].</summary>
        public float Value;
        /// <summary>Tier of <see cref="Value"/>.</summary>
        public RelationTier Tier;
        /// <summary>CP status.</summary>
        public CpKind Cp;
    }

    /// <summary>Read-only relationship queries for the UI (design/gdd/relationships.md). Rules live in Team and the event engine.</summary>
    public sealed partial class GameSession
    {
        /// <summary>
        /// Every pair of the player's roster: CPs first, then by |R| descending, then roster order. Empty without a team.
        /// </summary>
        public List<PairRelationView> RelationsView()
        {
            var list = new List<PairRelationView>();
            if (Team == null) return list;
            var r = Team.Roster;
            for (int i = 0; i < r.Count; i++)
                for (int j = i + 1; j < r.Count; j++)
                {
                    float v = Team.GetRelationship(r[i], r[j]);
                    list.Add(new PairRelationView { A = r[i], B = r[j], Value = v, Tier = Team.Tier(v), Cp = Team.GetCp(r[i], r[j]) });
                }
            // stable: List.Sort is not, so sort an index-tagged copy
            var tagged = new List<(PairRelationView v, int i)>();
            for (int k = 0; k < list.Count; k++) tagged.Add((list[k], k));
            tagged.Sort((x, y) =>
            {
                int c = (y.v.Cp != CpKind.None).CompareTo(x.v.Cp != CpKind.None);
                if (c != 0) return c;
                c = Math.Abs(y.v.Value).CompareTo(Math.Abs(x.v.Value));
                return c != 0 ? c : x.i.CompareTo(y.i);
            });
            list.Clear();
            foreach (var t in tagged) list.Add(t.v);
            return list;
        }
    }
}
