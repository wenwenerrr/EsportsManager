using System;
using System.Collections.Generic;
using System.Linq;
using EsportsManager.Events;
using EsportsManager.Growth;
using EsportsManager.Leagues;
using EsportsManager.Matches;
using EsportsManager.Players;
using EsportsManager.Segments;

namespace EsportsManager.EditorTools.Simulation
{
    /// <summary>
    /// The strategy bots of story 014, ported from tools/sim/sim5.py (fixG) plan_bot / plan_greedy / stage_tactic /
    /// decide_choice / bot_reneg / bot_renew / bot_poach_target / bot_poach_resp / bot_three / bot_bid_limit / resign_fill. They
    /// only DECIDE: every action goes through the game's public API (SegmentPlan validated by the club's SegmentRunner,
    /// SeasonFlow.SetTactic, TransferWindow answers), exactly what a player can do. The lineup follows league.md rule 1
    /// (LeagueAi.PickLineup) before every segment and stage, as the prototype applies pick_lineup to every club.
    /// </summary>
    /// <remarks>
    /// The thresholds below are the BOT DEFINITIONS of the prototype (not gameplay tuning): rest at stress 60 (+20 = two points),
    /// money mode below 4 segments of wages, renew / sign / retain affordability 3-6 segments, etc. Deviations forced by the game
    /// API (documented in the report): the player queues at most one poach target (the prototype's single offer, though the game
    /// allows two); the lineup is not re-picked inside the transfer window (a player cannot edit it there); the bot's view of
    /// opponents' tactics is their recorded history (it decides before the AI clubs of the same stage).
    /// </remarks>
    public sealed class SimBot
    {
        /// <summary>All bot ids in the prototype's order (sim5 BOTS).</summary>
        public static readonly string[] All =
            { "idle", "ai", "balanced", "early", "mid", "late", "star", "business", "counter", "greedy", "prerest", "contract", "scout", "kda", "bidup", "norest", "seller" };
        /// <summary>The "sensible" bots of the economy checks (sim5 SENSIBLE: renew-at-0 rule).</summary>
        public static readonly HashSet<string> Sensible = new HashSet<string>
            { "balanced", "early", "mid", "late", "star", "counter", "greedy", "prerest", "contract", "scout", "kda", "bidup", "norest", "seller" };

        // ---- bot definitions (sim5.py)
        private const float RestThreshold = 60f, RestDoubleMargin = 20f, NoRestThreshold = 101f;
        private const float MoneyModeSegments = 4f, StreamFourBelowSegments = 2f, MoneyBusinessStress = 70f;
        private const float PreRestTwo = 35f, PreRestOne = 20f;
        private const float BusinessRestStress = 70f, BusinessOfferStress = 75f, BusinessStreamStress = 85f;
        private const float ChoiceLeaveStress = 60f, ChoiceMoneyStress = 60f, ChoiceSpendSegments = 8f;
        private const float BusinessLeaveStress = 75f, BusinessMoneyStress = 70f;
        private const float RenegSegments = 4f, RenewSegments = 3f, BusinessRenewSegments = 2f, BusinessKeepRatio = 1.5f, KeepRatio = 2f;
        private const int ProspectAge = 21; private const float ProspectPot = 65f;
        private const float PoachLead = 3f, PoachSegments = 6f, RetainSegments = 3f;
        private const float SellBelowSegments = 3f, AuctionMissingSegments = 4f, ScoutSegments = 2f, AuctionRichSegments = 6f, AuctionRichExtra = 300000f, ScoutSmallSegments = 4f;
        private const float BidCeiling = 1.1f, BidupShare = 0.9f, BidupSegments = 3f, BidSegments = 4f;
        private const int ResignTarget = 6, IdleResignTarget = 5, ScoutResignTarget = 7;

        /// <summary>Bot id.</summary>
        public string Id { get; }
        /// <summary>True for the 'ai' bot (LeagueAi plans, AI tactics, the window on autopilot).</summary>
        public bool IsAi => Id == "ai";
        /// <summary>Plans the runner refused (a port bug if not 0): the segment then ran with the choice answers only.</summary>
        public int InvalidPlans { get; private set; }
        /// <summary>Windows the bot could not finish (handed to the AI rules).</summary>
        public int WindowFallbacks { get; private set; }
        /// <summary>The first refusal, for the log.</summary>
        public string FirstError { get; private set; }
        /// <summary>Why the first window fallback happened, for the log.</summary>
        public string FirstWindowNote { get; private set; }

        private string _starLane; // 'star' bot: chosen once per club managed (sim5 pick_star_lane)

        private SimBot(string id) { Id = id; }

        /// <summary>Called when the bot takes another club (after a firing): forgets per-club choices (the star lane).</summary>
        public void OnNewClub() { _starLane = null; }

        /// <summary>Creates a bot; throws for an unknown id.</summary>
        public static SimBot Create(string id)
        {
            if (Array.IndexOf(All, id) < 0) throw new ArgumentException("Unknown bot: " + id, nameof(id));
            return new SimBot(id);
        }

        // ================================================================== budget (sim5 Plan)

        private sealed class Budget
        {
            public int Left; public readonly int Max;
            public readonly Dictionary<long, int> Used = new Dictionary<long, int>();
            public readonly HashSet<long> Blocked = new HashSet<long>();
            public Budget(int total, int max) { Left = total; Max = max; }
            public bool Can(Player p) => Left > 0 && !Blocked.Contains(p.Id) && N(p) < Max;
            public int N(Player p) => Used.TryGetValue(p.Id, out int n) ? n : 0;
            public void Take(Player p) { Used[p.Id] = N(p) + 1; Left--; }
        }

        // ================================================================== segment plan

        /// <summary>The bot's plan, validated; an invalid plan is counted and replaced by the choice answers alone.</summary>
        public SegmentPlan SafePlan(LeagueWorld w, Club c, int seg)
        {
            var plan = Plan(w, c, seg);
            // The bot read World.PhaseStrength (cached until Invalidate); LeagueAi.Plan re-picks AI lineups WITHOUT invalidating,
            // so drop the cache here: the AI clubs then read fresh values exactly as in a league nobody looked at.
            w.Invalidate();
            if (c.Runner.TryValidate(plan, w.Context(), out var err)) return plan;
            InvalidPlans++;
            if (FirstError == null) FirstError = Id + " y" + w.Year + " s" + seg + ": " + err.Code + " player " + err.PlayerId;
            var fallback = new SegmentPlan();
            foreach (var a in plan.ChoiceAnswers) fallback.AnswerChoice(a.ChoiceId, a.Option);
            return fallback;
        }

        /// <summary>sim5 plan_bot (plan_ai for 'ai').</summary>
        public SegmentPlan Plan(LeagueWorld w, Club c, int seg)
        {
            if (IsAi) return w.Ai.Plan(c, seg);
            var st = c.Runner.GetState();
            var plan = new SegmentPlan();
            var b = new Budget(st.ActionPoints, st.MaxPerPlayer);
            bool pre = w.IsPreEventSegment(seg);
            foreach (var ch in st.PendingChoices)
            {
                int opt = DecideChoice(w, c, ch, pre);
                plan.AnswerChoice(ch.Id, opt);
                if (ch.PlayerId != null && ch.Options[opt].PutsOnLeave) b.Blocked.Add(ch.PlayerId.Value);
            }
            w.Ai.PickLineup(c);
            w.Invalidate();
            var team = c.Team;
            var starters = team.Starters();
            // media invitations (economy.md 媒体邀约, replaced champion fatigue 2026-10-30), one club point each. Bot definition
            // (story 014): idle answers nothing (= declined), business takes every one (money first), every other bot accepts when
            // short of money (funds < 4 W, its money mode) or when its starters are calm (mean stress < the AI line, 55).
            if (Id != "idle" && c.Runner.MediaInvitations.Count > 0)
            {
                double W = c.WagesPerSegment(w.SegmentsPerYear);
                double meanStress = starters.Count > 0 ? starters.Average(p => (double)p.Stress) : 0.0;
                bool accept = Id == "business" || team.Funds < MoneyModeSegments * W || meanStress < w.Config.media.aiStressBelow;
                if (accept)
                    foreach (var inv in c.Runner.MediaInvitations)
                        if (b.Left > 0) { plan.AcceptMedia(inv.Id); b.Left--; }
            }
            if (Id == "idle")
            {
                Sponsor(plan, b, st);
                return plan;
            }
            if (Id == "business")
            {
                foreach (var p in starters.OrderByDescending(p => p.Stress))
                    if (p.Stress > BusinessRestStress && b.Can(p)) { plan.Rest(p.Id); b.Take(p); }
                Sponsor(plan, b, st);
                foreach (var o in st.PendingOffers)
                {
                    var p = c.Find(o.PlayerId);
                    if (p != null && b.Can(p) && p.Stress < BusinessOfferStress) { plan.AcceptOffer(o.Id); b.Take(p); }
                }
                var order = team.Roster.OrderByDescending(p => p.Popularity).ToList();
                for (int pass = 0; pass < 2; pass++)
                    foreach (var p in order)
                        if (b.Can(p) && p.Stress < BusinessStreamStress) { plan.Stream(p.Id); b.Take(p); }
                return plan;
            }
            if (Id == "greedy") return PlanGreedy(w, c, plan, b, st);
            if (Id == "prerest" && pre)
                foreach (var p in starters.OrderByDescending(p => p.Stress))
                {
                    int n = p.Stress > PreRestTwo ? 2 : p.Stress > PreRestOne ? 1 : 0;
                    for (int i = 0; i < n; i++) if (b.Can(p)) { plan.Rest(p.Id); b.Take(p); }
                }
            var resting = Maint(w, c, plan, b, st, Id == "norest" ? NoRestThreshold : RestThreshold);
            foreach (var a in plan.Assignments) if (a.Action == SegmentAction.Rest) resting.Add(a.PlayerId);
            Func<Player, (TrainingTarget, int)> chooser;
            switch (Id)
            {
                case "early": case "mid": case "late":
                {
                    int k = Id == "early" ? 0 : Id == "mid" ? 1 : 2;
                    chooser = p => ((TrainingTarget)k, SpecOrLowest(w, p, k));
                    break;
                }
                case "kda":
                    chooser = p => (TrainingTarget.Early, KdaDim(w, p));
                    break;
                case "counter":
                {
                    int k = CounterPhase(w, c);
                    chooser = p => ((TrainingTarget)k, SpecOrLowest(w, p, k));
                    break;
                }
                case "star":
                {
                    if (_starLane == null) _starLane = PickStarLane(w, c);
                    var sp = team.GetStarter(_starLane);
                    int sph = _starLane == "adc" ? 2 : (_starLane == "jungle" || _starLane == "top") ? 0
                        : sp != null && w.Ai.PhaseRating(sp, 2) >= w.Ai.PhaseRating(sp, 0) ? 2 : 0;
                    chooser = p =>
                    {
                        if (sp != null && p.Id == sp.Id && p.MainLane == _starLane) return ((TrainingTarget)sph, SpecOrLowest(w, p, sph));
                        int k = w.Ai.WeakestPhase(p);
                        return ((TrainingTarget)k, LowestDim(w, p, k));
                    };
                    break;
                }
                default: // balanced, prerest, norest, contract, scout, bidup
                    chooser = p => { int k = w.Ai.WeakestPhase(p); return ((TrainingTarget)k, LowestDim(w, p, k)); };
                    break;
            }
            TrainRest(w, c, plan, b, resting, chooser);
            return plan;
        }

        private static void Sponsor(SegmentPlan plan, Budget b, SegmentState st)
        {
            int n = Math.Max(0, Math.Min(st.SponsorAttemptsRemaining, b.Left));
            plan.SponsorPoints += n;
            b.Left -= n;
        }

        // sim5 maint: rest above the threshold, fill sponsor slots, money mode below 4 W (offers + streams), else bench offers.
        private HashSet<long> Maint(LeagueWorld w, Club c, SegmentPlan plan, Budget b, SegmentState st, float restThr)
        {
            var team = c.Team;
            var starters = team.Starters();
            var starterIds = new HashSet<long>(starters.Select(p => p.Id));
            var resting = new HashSet<long>();
            foreach (var p in starters.OrderByDescending(p => p.Stress))
            {
                int n = p.Stress > restThr + RestDoubleMargin ? 2 : p.Stress > restThr ? 1 : 0;
                for (int i = 0; i < n; i++) if (b.Can(p)) { plan.Rest(p.Id); b.Take(p); resting.Add(p.Id); }
            }
            Sponsor(plan, b, st);
            double W = c.WagesPerSegment(w.SegmentsPerYear);
            if (team.Funds < MoneyModeSegments * W)
            {
                foreach (var o in st.PendingOffers)
                {
                    var p = c.Find(o.PlayerId);
                    if (p != null && p.Stress < MoneyBusinessStress && b.Can(p)) { plan.AcceptOffer(o.Id); b.Take(p); }
                }
                int n = team.Funds >= StreamFourBelowSegments * W ? 2 : 4;
                var cands = team.Roster.Where(p => !resting.Contains(p.Id) && !b.Blocked.Contains(p.Id))
                    .OrderBy(p => starterIds.Contains(p.Id) ? 1 : 0).ThenByDescending(p => p.Popularity).Take(n).ToList();
                foreach (var p in cands) if (b.Can(p)) { plan.Stream(p.Id); b.Take(p); }
            }
            else
                foreach (var o in st.PendingOffers)
                {
                    var p = c.Find(o.PlayerId);
                    if (p != null && !starterIds.Contains(p.Id) && b.Can(p)) { plan.AcceptOffer(o.Id); b.Take(p); }
                }
            return resting;
        }

        // sim5 train_rest: starters weakest-rated first (resting ones skipped), then the bench youngest first on its weakest phase.
        private static void TrainRest(LeagueWorld w, Club c, SegmentPlan plan, Budget b, HashSet<long> resting, Func<Player, (TrainingTarget, int)> chooser)
        {
            var starters = c.Team.Starters();
            var starterIds = new HashSet<long>(starters.Select(p => p.Id));
            foreach (var p in starters.OrderBy(p => p.GetLaneScore(p.MainLane)))
            {
                if (resting.Contains(p.Id)) continue;
                while (b.Can(p)) { var (t, f) = chooser(p); plan.Train(p.Id, t, f); b.Take(p); }
            }
            foreach (var p in c.Team.Roster.Where(p => !starterIds.Contains(p.Id)).OrderBy(p => p.Age))
                while (b.Can(p)) { int k = w.Ai.WeakestPhase(p); plan.Train(p.Id, (TrainingTarget)k, LowestDim(w, p, k)); b.Take(p); }
        }

        /// <summary>The lowest main-lane dimension of a phase (ties: config order).</summary>
        public static int LowestDim(LeagueWorld w, Player p, int phase)
        {
            var dims = w.Growth.Map.PhaseDims(p.MainLane, phase);
            int best = dims[0];
            foreach (int d in dims) if (p.GetDimension(p.MainLane, d) < p.GetDimension(p.MainLane, best)) best = d;
            return best;
        }

        /// <summary>sim5 spec_or_lowest: the phase's first specialty dimension unless near the ceiling, else the lowest dimension.</summary>
        public static int SpecOrLowest(LeagueWorld w, Player p, int phase)
        {
            foreach (var sp in w.Growth.Progress(p))
                if (sp.Phase == phase) { if (!w.Growth.IsNearCap(p, sp.DimensionIndex)) return sp.DimensionIndex; break; }
            return LowestDim(w, p, phase);
        }

        // kda bot: early phase with the kda dimension as focus (its first early dimension when the lane has no early kda).
        private static int KdaDim(LeagueWorld w, Player p)
        {
            var lane = w.Players.FindLane(p.MainLane);
            int kda = PlayerConfig.DimIndex(lane, "kda");
            if (kda >= 0 && w.Growth.Map.PhaseOf(p.MainLane, kda) == 0) return kda;
            return w.Growth.Map.PhaseDims(p.MainLane, 0)[0];
        }

        // sim5 counter_phase: the phase that beats the dominant lean of the 4 strongest other clubs.
        private static int CounterPhase(LeagueWorld w, Club c)
        {
            var all = w.Clubs.Where(o => w.PhaseStrength(o) != null).ToList();
            var others = all.Where(o => o.Id != c.Id).OrderByDescending(o => Mean3(w.PhaseStrength(o))).Take(4).ToList();
            var med = new double[3];
            for (int k = 0; k < 3; k++) med[k] = SimMath.Median(all.Select(o => (double)w.PhaseStrength(o)[k]));
            var cnt = new int[3];
            foreach (var o in others)
            {
                var s = w.PhaseStrength(o);
                int best = 0;
                for (int k = 1; k < 3; k++) if (s[k] - med[k] > s[best] - med[best]) best = k;
                cnt[best]++;
            }
            int dom = 0;
            for (int k = 1; k < 3; k++) if (cnt[k] > cnt[dom]) dom = k;
            return CounterOf(w, dom);
        }

        /// <summary>The phase that beats <paramref name="phase"/> in the match cycle (match.md F7: early beats late, mid early, late mid).</summary>
        public static int CounterOf(LeagueWorld w, int phase)
        {
            foreach (var r in w.Match.cycle.relations) if ((int)r.weakens == phase) return (int)r.beats;
            return phase;
        }

        private static double Mean3(float[] s) => s == null ? 0 : (s[0] + s[1] + s[2]) / 3.0;

        // sim5 pick_star_lane: jungle / mid / adc with the largest starter lead over the other clubs' mean in that lane.
        private static string PickStarLane(LeagueWorld w, Club c)
        {
            string bl = "adc"; double best = double.MinValue;
            foreach (var l in new[] { "jungle", "mid", "adc" })
            {
                var p = c.Team.GetStarter(l);
                if (p == null) continue;
                var others = w.Clubs.Where(o => o.Id != c.Id && o.Team.GetStarter(l) != null).Select(o => (double)o.Team.GetStarter(l).GetLaneScore(l)).ToList();
                if (others.Count == 0) continue;
                double d = p.GetLaneScore(l) - others.Average();
                if (d > best) { best = d; bl = l; }
            }
            return bl;
        }

        // sim5 plan_greedy: every training point goes to the (starter, phase or command) that most raises the mean p0 against the
        // 7 opponents (their last tactic; ours = our last tactic); bench youngest first afterwards.
        private SegmentPlan PlanGreedy(LeagueWorld w, Club c, SegmentPlan plan, Budget b, SegmentState st)
        {
            var resting = Maint(w, c, plan, b, st, RestThreshold);
            var cfg = w.Match;
            var layout = w.Tournament.Simulator.Layout;
            var tac = c.TacticHistory.Count > 0 ? c.TacticHistory[c.TacticHistory.Count - 1] : MatchTactic.Invade;
            var team = c.Team;
            if (team.Starters().Count == layout.LaneCount)
            {
                var lineup = w.Tournament.LineupOf(team, tac);
                var input = MatchFormulas.BuildSide(cfg, layout, lineup, false);
                var opps = new List<SideEvaluation>();
                foreach (var o in w.Clubs)
                {
                    if (o.Id == c.Id || o.Team.Starters().Count < layout.LaneCount) continue;
                    var tb = o.TacticHistory.Count > 0 ? o.TacticHistory[o.TacticHistory.Count - 1] : MatchTactic.Invade;
                    opps.Add(MatchFormulas.EvaluateSide(cfg, layout, MatchFormulas.BuildSide(cfg, layout, w.Tournament.LineupOf(o.Team, tb), false), tb));
                }
                double Obj(SideInput inp)
                {
                    var A = MatchFormulas.EvaluateSide(cfg, layout, inp, tac);
                    double s = 0;
                    foreach (var B in opps) s += MatchFormulas.EvaluateGame(cfg, A, B).P0;
                    return s / opps.Count;
                }
                int n = layout.LaneCount;
                var cmdEff = new double[n]; var asr = new double[n];
                for (int i = 0; i < n; i++)
                {
                    var s = lineup.Starters[layout.LaneIds[i]];
                    cmdEff[i] = MatchFormulas.EffectiveValue(cfg.effective, s.Dimensions[layout.CommandIndex[i]], s.Mood, s.Stress, s.Resolute,
                        MatchFormulas.LaneFactor(s.OnMainLane, layout.OffLaneDiscount, s.OffLaneMultiplier));
                    asr[i] = s.Assertive;
                }
                double cur = Obj(input);
                var add = new float[n][];
                float intensity = w.SegmentConfig.training.intensity;
                var targets = new[] { TrainingTarget.Early, TrainingTarget.Mid, TrainingTarget.Late, TrainingTarget.Command };
                while (b.Left > 0 && opps.Count > 0)
                {
                    double bestG = double.NaN; int bi = -1; TrainingTarget bt = TrainingTarget.Early; int bfd = -1; float[] bdl = null; SideInput binp = null; double[] bcmd = null;
                    for (int i = 0; i < n; i++)
                    {
                        string laneId = layout.LaneIds[i];
                        var p = team.GetStarter(laneId);
                        if (p == null || resting.Contains(p.Id) || p.MainLane != laneId || !b.Can(p)) continue;
                        if (add[i] == null) add[i] = new float[w.Players.FindLane(laneId).dimensions.Length];
                        var orig = p.GetRadar(laneId);
                        float cap = w.Growth.Cap(p);
                        foreach (var t in targets)
                        {
                            int fd = t == TrainingTarget.Command ? -1 : LowestDim(w, p, (int)t);
                            var dl = w.Growth.PointGains(p, t, fd, w.Growth.BaseAmount(p, t, intensity, 1f));
                            var virt = new float[orig.Length];
                            for (int d = 0; d < orig.Length; d++) virt[d] = orig[d] < cap ? Math.Min(cap, orig[d] + add[i][d] + dl[d]) : orig[d];
                            var inp2 = WithLane(cfg, layout, input, i, p, virt, cmdEff, asr, out double[] cmd2);
                            double g = Obj(inp2) - cur;
                            if (bi < 0 || g > bestG) { bestG = g; bi = i; bt = t; bfd = fd; bdl = dl; binp = inp2; bcmd = cmd2; }
                        }
                    }
                    if (bi < 0) break;
                    var bp = team.GetStarter(layout.LaneIds[bi]);
                    for (int d = 0; d < bdl.Length; d++) add[bi][d] += bdl[d];
                    input = binp; cmdEff = bcmd; cur += bestG;
                    plan.Train(bp.Id, bt, bfd); b.Take(bp);
                }
            }
            var starterIds = new HashSet<long>(team.Starters().Select(p => p.Id));
            foreach (var p in team.Roster.Where(p => !starterIds.Contains(p.Id)).OrderBy(p => p.Age))
                while (b.Can(p)) { int k = w.Ai.WeakestPhase(p); plan.Train(p.Id, (TrainingTarget)k, LowestDim(w, p, k)); b.Take(p); }
            return plan;
        }

        // The side input with lane i recomputed from virtual main-lane values (BuildSide steps 1-3 for one main-lane starter).
        private static SideInput WithLane(MatchConfig cfg, PhaseLayout layout, SideInput src, int i, Player p, float[] virt, double[] cmdEff, double[] asr, out double[] cmd2)
        {
            var r = new double[src.Ratings.Length][];
            for (int j = 0; j < r.Length; j++) r[j] = src.Ratings[j];
            double res = p.GetTraitMultiplier(PlayerEffectKeys.StressVarianceImpact);
            var row = new double[MatchPhases.Count];
            for (int k = 0; k < MatchPhases.Count; k++)
            {
                var idx = layout.DimIndexes[i][k];
                var vals = new double[idx.Length];
                for (int j = 0; j < idx.Length; j++) vals[j] = MatchFormulas.EffectiveValue(cfg.effective, virt[idx[j]], p.Mood, p.Stress, res, 1.0);
                row[k] = MatchFormulas.PhaseRating(vals);
            }
            r[i] = row;
            cmd2 = (double[])cmdEff.Clone();
            cmd2[i] = MatchFormulas.EffectiveValue(cfg.effective, virt[layout.CommandIndex[i]], p.Mood, p.Stress, res, 1.0);
            return new SideInput
            {
                Ratings = r, Chemistry = src.Chemistry, Command = MatchFormulas.CommandScore(cmd2, asr), AverageStress = src.AverageStress,
                AverageResolute = src.AverageResolute, Effects = src.Effects,
            };
        }

        // ================================================================== choices (sim5 decide_choice, bot thresholds)

        private int DecideChoice(LeagueWorld w, Club c, PendingChoice ch, bool pre)
        {
            if (Id == "idle") return ch.DefaultOption;
            string kind = w.Config.ChoiceKind(ch.EventId);
            var a = ch.PlayerId != null ? c.Find(ch.PlayerId.Value) : null;
            double W = c.WagesPerSegment(w.SegmentsPerYear);
            if (Id == "business")
                switch (kind)
                {
                    case "money": return a != null && a.Stress < BusinessMoneyStress ? 0 : 1;
                    case "leave": return a != null && a.Stress > BusinessLeaveStress && !pre ? 0 : 1;
                    case "spend": return 1;
                    case "conflict": return 0;
                    default: return ch.DefaultOption;
                }
            switch (kind)
            {
                case "leave": return a != null && a.Stress > ChoiceLeaveStress && !pre ? 0 : 1;
                case "money": return c.Team.Funds < MoneyModeSegments * W && a != null && a.Stress < ChoiceMoneyStress ? 0 : 1;
                case "spend":
                {
                    double cost = 0;
                    foreach (var fx in ch.Options[0].Effects) if (fx.Type == EffectType.Funds && fx.Value < 0) cost -= fx.Value;
                    return c.Team.Funds - cost >= ChoiceSpendSegments * W ? 0 : 1;
                }
                case "conflict": return 0;
                default: return ch.DefaultOption;
            }
        }

        // ================================================================== event stages (sim5 stage_tactic)

        /// <summary>Before a stage the club plays: lineup rule 1, then the bot's tactic.</summary>
        public void PrepareStage(LeagueWorld w, Club c)
        {
            var sf = w.Season;
            var ev = sf.Current.Event;
            bool bracket = sf.Phase == EsportsManager.Session.EventPhase.PlayoffPrep || ev.Type == EventType.Finals;
            if (bracket && !ev.InBracket(c.Id)) return;
            w.Ai.PickLineup(c);
            w.Invalidate();
            var opp = bracket ? w.Clubs[ev.FirstOpponent(c.Id)] : null;
            int bo = bracket ? (ev.Type == EventType.Finals ? w.Match.format.finalsSemiBestOf : w.Match.format.playoffBestOf) : w.Match.format.regularBestOf;
            MatchTactic t;
            if (IsAi) t = bracket ? w.Ai.PlayoffTactic(c, opp) : w.Ai.RegularTactic(c, ev.EventIndex);
            else
                switch (Id)
                {
                    case "idle": case "kda": case "early": t = MatchTactic.Invade; break;
                    case "mid": t = MatchTactic.Teamfight; break;
                    case "late": t = MatchTactic.Develop; break;
                    case "counter": case "greedy":
                        t = BestResponse(w, c, opp == null ? w.Clubs.Where(o => o.Id != c.Id).ToList() : new List<Club> { opp }, bo);
                        break;
                    default: t = OwnFocus(w, c, opp); break;
                }
            var e = sf.SetTactic(t, false);
            if (!e.IsNone) throw new InvalidOperationException("SetTactic refused: " + e.Code);
        }

        /// <summary>sim5 own_focus: the phase with the largest lead over the league median (others on the radar scale) or the opponent's radar.</summary>
        public static MatchTactic OwnFocus(LeagueWorld w, Club c, Club opp)
        {
            var me = w.PhaseStrength(c);
            if (me == null) return MatchTactic.Invade;
            var gap = new float[3];
            for (int k = 0; k < 3; k++)
            {
                if (opp != null) { var os = w.Ai.Radar(w.PhaseStrength(opp)); gap[k] = os == null ? 0f : me[k] - os[k]; continue; }
                var vals = new List<float> { me[k] };
                foreach (var o in w.Clubs) { if (o.Id == c.Id) continue; var r = w.Ai.Radar(w.PhaseStrength(o)); if (r != null) vals.Add(r[k]); }
                gap[k] = me[k] - LeagueAi.Median(vals);
            }
            return w.Ai.TacticOfPhase(LeagueAi.ArgMax(gap));
        }

        // sim5 best_response: the tactic maximising the summed series win chance against the opponents' predicted tactics
        // (their last recorded tactic, else their own focus).
        private static MatchTactic BestResponse(LeagueWorld w, Club c, List<Club> opps, int bo)
        {
            var cfg = w.Match;
            var layout = w.Tournament.Simulator.Layout;
            if (c.Team.Starters().Count < layout.LaneCount) return MatchTactic.Invade;
            var me = MatchFormulas.BuildSide(cfg, layout, w.Tournament.LineupOf(c.Team, MatchTactic.Invade), false);
            var evs = new List<SideEvaluation>();
            foreach (var o in opps)
            {
                if (o.Team.Starters().Count < layout.LaneCount) continue;
                var pt = o.TacticHistory.Count > 0 ? o.TacticHistory[o.TacticHistory.Count - 1] : OwnFocus(w, o, null);
                evs.Add(MatchFormulas.EvaluateSide(cfg, layout, MatchFormulas.BuildSide(cfg, layout, w.Tournament.LineupOf(o.Team, pt), false), pt));
            }
            double best = double.MinValue; var bt = MatchTactic.Invade;
            foreach (var t in SimMath.Tactics)
            {
                var a = MatchFormulas.EvaluateSide(cfg, layout, me, t);
                double v = 0;
                foreach (var e in evs) v += SimMath.SeriesProb(MatchFormulas.EvaluateGame(cfg, a, e).P0, bo);
                if (v > best + 1e-12) { best = v; bt = t; }
            }
            return bt;
        }

        // ================================================================== transfer window

        /// <summary>
        /// Answers every player decision of the open window until it closes (sim5 bot_* window rules, mapped onto the rev 4 hub:
        /// the old three-choice becomes listing + poach + scout-or-auction in the hub, then free-agent signing and "完成转会").
        /// </summary>
        public void DriveWindow(LeagueWorld w, Club me)
        {
            var win = w.Window;
            bool prepared = false;
            for (int guard = 0; w.Window != null; guard++)
            {
                if (guard > 5000) { WindowFallbacks++; FirstWindowNote = FirstWindowNote ?? ("y" + w.Year + " stuck at " + win.Waiting); win.HandOverToAi(); break; }
                switch (win.Waiting)
                {
                    case TransferWait.Retirement:
                        foreach (var r in win.Retirements.Where(r => r.ClubId == me.Id && r.Answer == null).ToList())
                            win.AnswerRetirement(r.Player.Id, Id == "idle" ? RetireAnswer.Agree : win.AiRetireAnswer(me, r.Player));
                        break;
                    case TransferWait.Renewal:
                        foreach (var rc in win.Renewals.Where(r => r.ClubId == me.Id && r.Years == null).ToList())
                        {
                            int years = Renew(w, me, rc);
                            if (years > 0) win.Renew(rc.Player.Id, years); else win.Release(rc.Player.Id);
                        }
                        break;
                    case TransferWait.PoachResponse:
                    {
                        var o = win.PendingIncoming;
                        bool accept = !o.CanRetain || PoachAccept(w, me, o);
                        if (win.RespondPoach(accept) != TransferError.None) win.RespondPoach(true);
                        break;
                    }
                    case TransferWait.Hub:
                        if (!prepared)
                        {
                            prepared = true;
                            var t = PoachTarget(w, win, me);
                            if (t != null) win.Poach(t.Id, out _);
                            if (HubChoice(w, win, me)) continue; // entered the auction (the window already ran on)
                            break;
                        }
                        Resign(w, win, me);
                        var fe = win.Finish();
                        if (fe != TransferError.None)
                        {
                            WindowFallbacks++;
                            FirstWindowNote = FirstWindowNote ?? ("y" + w.Year + " Finish " + fe + ": roster " + win.EffectiveRoster(me) + ", missing [" + string.Join(",", win.PlayerMissingLanes()) + "], funds " + me.Team.Funds);
                            win.HandOverToAi();
                        }
                        continue;
                    case TransferWait.AuctionBid:
                    {
                        var lot = win.CurrentLot;
                        double lim = BidLimit(w, win, me, lot.Player);
                        if (lim > 0) win.BidAuto((long)Math.Floor(lim)); else win.BidExit();
                        break;
                    }
                    case TransferWait.AuctionReview: win.ConfirmAuction(); continue;
                }
                if (w.Window != null) win.Continue();
            }
        }

        private static bool IsStarter(Club c, Player p) => c.Team.LaneOf(p) != null;

        private static bool SoleMain(Club c, Player p) => c.Team.Roster.Count(q => q.MainLane == p.MainLane) <= 1;

        // sim5 bot_renew (bot_renew_zero = fixG): years, then keep / affordability.
        private int Renew(LeagueWorld w, Club me, RenewalCase rc)
        {
            var p = rc.Player;
            int years = Id == "contract" ? 3 : Id == "idle" ? 2 : p.Age <= 23 ? 3 : p.Age <= 27 ? 2 : 1;
            long ask = rc.Ask[years - 1];
            if (Id == "idle") return years;
            double bill = TransferWindow.WageBill(me) - p.Salary + ask;
            bool st = IsStarter(me, p), sole = SoleMain(me, p);
            double ratio = w.Economy.Value(p) / (ask / w.Economy.WageIndex);
            long funds = me.Team.Funds;
            int spy = w.SegmentsPerYear;
            if (Id == "business")
            {
                bool keepB = sole || (st && ratio >= BusinessKeepRatio);
                return keepB && funds >= BusinessRenewSegments * bill / spy ? years : 0;
            }
            if (Sensible.Contains(Id) && (st || sole)) return funds >= 0 ? years : 0;
            bool keep = st || sole || (p.Age <= ProspectAge && w.Economy.PotentialEstimate(p) >= ProspectPot) || ratio >= KeepRatio;
            return keep && funds >= RenewSegments * bill / spy ? years : 0;
        }

        // sim5 bot_poach_target: the best-rated main-lane starter of another club in OUR weakest lane, at least 3 better than our
        // starter there, affordable with 6 segments of the new wage bill left.
        private Player PoachTarget(LeagueWorld w, TransferWindow win, Club me)
        {
            if (Id == "idle" || Id == "business" || me.Team.Roster.Count >= w.Config.ai.maxRoster) return null;
            string wl = w.WeakestLane(me);
            var cur = me.Team.GetStarter(wl);
            float curR = cur != null && cur.MainLane == wl ? cur.GetLaneScore(wl) : 0f;
            Player best = null; float br = 0f;
            double bill0 = TransferWindow.WageBill(me);
            foreach (var o in win.PlayerPoachTargets())
            {
                var p = o.Player;
                if (p.MainLane != wl) continue;
                float r = p.GetLaneScore(p.MainLane);
                if (r < curR + PoachLead) continue;
                double bill = bill0 + w.Economy.MarketSalary(p);
                if (me.Team.Funds - o.Fee < PoachSegments * bill / w.SegmentsPerYear) continue;
                if (best == null || r > br) { best = p; br = r; }
            }
            return best;
        }

        // sim5 bot_poach_resp: retain a starter when 3 segments of the new wage bill stay covered (idle / business always accept).
        private bool PoachAccept(LeagueWorld w, Club me, PoachOffer o)
        {
            var p = o.Player;
            if (Id == "idle" || Id == "business" || !IsStarter(me, p)) return true;
            double bill = TransferWindow.WageBill(me) - p.Salary + o.RetainSalary;
            return !(me.Team.Funds >= RetainSegments * bill / w.SegmentsPerYear);
        }

        // sim5 bot_three on the rev 4 hub: the same decision per bot (sell / scout / auction / nothing); selling lists for the
        // auction, then the bot enters it only when its rule picked the auction. True when the auction was entered.
        private bool HubChoice(LeagueWorld w, TransferWindow win, Club me)
        {
            var team = me.Team;
            double W = me.WagesPerSegment(w.SegmentsPerYear);
            double minLot = win.MinLotFirstBid() == long.MaxValue ? 1e9 : win.MinLotFirstBid();
            float scoutCost = w.Config.talent.scoutCost;
            int max = w.Config.ai.maxRoster;
            var starters = new HashSet<long>(team.Starters().Select(p => p.Id));
            var bench = team.Roster.Where(p => !starters.Contains(p.Id)).ToList();
            void Sell(IEnumerable<Player> ps) { foreach (var p in ps.ToList()) win.ListForAuction(p.Id); }
            void Scout(string lane) { if (win.PlayerCanScout(lane)) win.Scout(lane); }
            bool Auction() => win.EnterAuction() == TransferError.None;
            switch (Id)
            {
                case "idle": return false;
                case "business":
                    if (team.Roster.Count >= 7)
                    {
                        var outL = new List<Player>();
                        foreach (var p in bench.OrderByDescending(p => w.Economy.Value(p))) { if (outL.Count >= 2) break; if (win.CanList(me, p, outL.Count)) outL.Add(p); }
                        Sell(outL);
                    }
                    return false;
                case "bidup": return Auction();
                case "seller":
                {
                    // long-horizon bot (not in the prototype): scouts the weakest lane and lists its most valuable spare player every year
                    if (team.Roster.Count < max && team.Funds >= scoutCost + ScoutSegments * W) Scout(w.WeakestLane(me));
                    var spare = team.Roster.Where(p => w.Market(p).JoinedYear != win.Year && !SoleMain(me, p) && win.CanList(me, p, 0)).OrderByDescending(p => w.Economy.Value(p)).FirstOrDefault();
                    if (spare != null) win.ListForAuction(spare.Id);
                    return false;
                }
                case "scout":
                    if (team.Roster.Count < max && team.Funds >= scoutCost + ScoutSegments * W) Scout(w.WeakestLane(me));
                    return false;
                default:
                {
                    if (team.Funds < SellBelowSegments * W)
                    {
                        Sell(bench.OrderBy(p => w.Economy.Value(p) / Math.Max(1, p.Salary)).Take(1).Where(p => win.CanList(me, p, 0)));
                        return false;
                    }
                    var missing = w.MissingLanes(me);
                    if (team.Roster.Count < 6 || missing.Count > 0)
                    {
                        if (team.Funds >= minLot + AuctionMissingSegments * W) return Auction();
                        if (team.Roster.Count < max && team.Funds >= scoutCost + ScoutSegments * W) Scout(missing.Count > 0 ? missing[0] : w.WeakestLane(me));
                        return false;
                    }
                    if (team.Funds >= AuctionRichSegments * W + AuctionRichExtra) return Auction();
                    if (team.Roster.Count <= 6 && team.Funds >= scoutCost + ScoutSmallSegments * W) Scout(w.WeakestLane(me));
                    return false;
                }
            }
        }

        // sim5 bot_bid_limit
        private double BidLimit(LeagueWorld w, TransferWindow win, Club me, Player p)
        {
            double W = me.WagesPerSegment(w.SegmentsPerYear);
            double v = w.Economy.Value(p);
            if (Id == "bidup") return Math.Min(BidupShare * v, me.Team.Funds - BidupSegments * W);
            float nd = win.Need(me, p.MainLane);
            if (nd == 0f && me.Team.Roster.Count >= 6) return 0;
            var x = w.Config.transfer;
            return Math.Min(v * (x.bidBase + x.bidNeed * nd) * BidCeiling, me.Team.Funds - BidSegments * W);
        }

        // sim5 resign_fill for bots: empty lanes, then up to the target (weakest lane first) while 3 segments of the new bill are
        // covered; then, ignoring money, until >= 5 players and every lane has a main-lane player.
        private void Resign(LeagueWorld w, TransferWindow win, Club me)
        {
            var team = me.Team;
            int max = w.Config.ai.maxRoster, min = w.Config.ai.minRoster, spy = w.SegmentsPerYear;
            int target = Id == "idle" ? IdleResignTarget : Id == "scout" || Id == "seller" ? ScoutResignTarget : ResignTarget;
            bool Afford(Player p) => team.Funds >= RenewSegments * (TransferWindow.WageBill(me) + win.ResignAsk(p).Total) / (double)spy;
            Player Best(IEnumerable<Player> cands) { Player b = null; foreach (var p in cands) if (b == null || p.GetLaneScore(p.MainLane) > b.GetLaneScore(b.MainLane)) b = p; return b; }
            foreach (var lane in w.Players.lanes)
            {
                if (win.EffectiveRoster(me) >= max) break;
                if (!win.PlayerMissingLanes().Contains(lane.id)) continue;
                var p = Best(win.SignablePool().Where(q => team.CanStart(q)).ToList().Where(q => q.MainLane == lane.id && Afford(q)));
                if (p != null) win.SignFree(p.Id);
            }
            while (win.EffectiveRoster(me) < target)
            {
                string wl = w.WeakestLane(me);
                var pool = win.SignablePool().Where(q => team.CanStart(q)).ToList();
                var p = Best(pool.Where(q => q.MainLane == wl && Afford(q))) ?? Best(pool.Where(Afford));
                if (p == null || win.SignFree(p.Id) != TransferError.None) break;
            }
            for (int guard = 0; guard < 20 && (win.EffectiveRoster(me) < min || (win.PlayerMissingLanes().Count > 0 && win.EffectiveRoster(me) < max)); guard++)
            {
                var missing = win.PlayerMissingLanes();
                var pool = win.SignablePool().Where(q => team.CanStart(q)).ToList();
                var p = Best(missing.Count > 0 ? pool.Where(q => missing.Contains(q.MainLane)) : pool);
                if (p == null || win.SignFree(p.Id) != TransferError.None) break;
            }
        }
    }
}
