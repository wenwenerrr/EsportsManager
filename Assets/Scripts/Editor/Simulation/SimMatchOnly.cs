using System;
using System.Collections.Generic;
using System.Linq;
using EsportsManager.Growth;
using EsportsManager.Leagues;
using EsportsManager.Matches;
using EsportsManager.Players;

namespace EsportsManager.EditorTools.Simulation
{
    /// <summary>
    /// Formula-level balance checks on the game's own MatchFormulas / GrowthSystem with the shipped config: match.md BV1 / BV2 /
    /// BV3 / BV5 (the match-only generator of match.md: r = 60 + style offset + N(0, 4), chemistry 70, command 70, no hooks,
    /// maximin equilibrium, 1000 pairs per group), growth.md GV1 (one-phase calibration) and GV5 (each specialty's dG on the
    /// match.md full example, A invade vs B develop). Python reference: tools/sim/verify5.py. The Gaussian draws come from the
    /// game's KeyedRandom (seed 1), so values match the prototype statistically, not draw for draw.
    /// </summary>
    public static class SimMatchOnly
    {
        /// <summary>Results of the checks (values and the formatted rows).</summary>
        public sealed class Result
        {
            /// <summary>BV1: group -> mean maximin p of side A (groups EvL, MvE, LvM, Evbal, Mvbal, Lvbal).</summary>
            public Dictionary<string, double> Bv1 = new Dictionary<string, double>();
            /// <summary>BV1 at b = 12 and b = 0 (record).</summary>
            public Dictionary<string, double> Bv1b12 = new Dictionary<string, double>(), Bv1b0 = new Dictionary<string, double>();
            /// <summary>BV2: own-tactic p swing mean / max over every (pair, B tactic); the budget-equivalent p swing.</summary>
            public double Bv2Mean, Bv2Max, Bv2Budget, Bv2MeanB0;
            /// <summary>BV3: equilibrium p and same-tactic p at mean gaps 3 / 5 / 10.</summary>
            public double[] Bv3Eq = new double[3], Bv3Same = new double[3];
            /// <summary>BV5: single-game p0 gain of stress 50 -> 20 (mean, max).</summary>
            public double Bv5Mean, Bv5Max;
            /// <summary>GV1: year-1 phase gain over every lane x phase x (focus dim / none): min / max / mean; jungle early with focus by year.</summary>
            public double Gv1Min, Gv1Max, Gv1Mean; public double[] Gv1JungleE = new double[3];
            /// <summary>GV5: specialty id -> (dG, d eq p).</summary>
            public List<(string Id, double DG, double DEq)> Gv5 = new List<(string, double, double)>();
            /// <summary>Full example sanity: S_A, S_B, Base, p0 (A invade, B develop).</summary>
            public double[] ExSA = new double[3], ExSB = new double[3]; public double ExBase, ExP0;
            /// <summary>The cycle strength s and kappa_s used.</summary>
            public double S, KappaS;
        }

        private static readonly double[] AE = { 66, 70, 66, 64, 66 }, AM = { 60, 62, 60, 58, 62 }, AL = { 56, 56, 57, 56, 57 };
        private static readonly double[] BE = { 58, 60, 58, 56, 58 }, BM = { 62, 62, 63, 60, 62 }, BL = { 70, 68, 70, 72, 68 };

        /// <summary>A side from per-lane phase ratings (lanes in layout order), chemistry 70, command 70, stress 0.</summary>
        public static SideInput Side(double[] e, double[] m, double[] l, IReadOnlyList<SpecialtyEffect> hooks = null, double command = 70, double stress = 0)
        {
            var r = new double[e.Length][];
            for (int i = 0; i < e.Length; i++) r[i] = new[] { e[i], m[i], l[i] };
            return new SideInput
            {
                Ratings = r, Chemistry = 70, Command = command, AverageStress = stress, AverageResolute = 1.0,
                Effects = hooks ?? (IReadOnlyList<SpecialtyEffect>)Array.Empty<SpecialtyEffect>(),
            };
        }

        /// <summary>Runs every check on <paramref name="cfg"/> with <paramref name="pairs"/> random pairs per group (GDD: 1000).</summary>
        public static Result Run(SimConfigs cfg, int pairs = 1000)
        {
            var m = cfg.Match;
            var layout = new PhaseLayout(m, cfg.Players);
            var res = new Result { S = m.cycle.strength, KappaS = m.effective.stressFactor };
            int lanes = layout.LaneCount;
            var keys = new KeyedRandom(1);

            // ---- full example
            {
                var A = MatchFormulas.EvaluateSide(m, layout, Side(AE, AM, AL), MatchTactic.Invade);
                var B = MatchFormulas.EvaluateSide(m, layout, Side(BE, BM, BL), MatchTactic.Develop);
                var g = MatchFormulas.EvaluateGame(m, A, B);
                for (int k = 0; k < 3; k++) { res.ExSA[k] = A.Strength[k]; res.ExSB[k] = B.Strength[k]; }
                res.ExBase = g.Base; res.ExP0 = g.P0;
            }

            // ---- BV1 / BV2 (generator of match.md)
            var groups = new (string Name, int A, int B)[] { ("EvL", 0, 2), ("MvE", 1, 0), ("LvM", 2, 1), ("Evbal", 0, -1), ("Mvbal", 1, -1), ("Lvbal", 2, -1) };
            void Bv1(double bias, Dictionary<string, double> into, List<double> swings, KeyedStream rnd)
            {
                foreach (var gp in groups)
                {
                    double sum = 0;
                    for (int i = 0; i < pairs; i++)
                    {
                        var a = Gen(rnd, gp.A, bias, lanes); var b = Gen(rnd, gp.B, bias, lanes);
                        sum += SimMath.EquilibriumValue(m, layout, a, b, out _);
                        if (swings != null) SwingsOf(m, layout, a, b, swings);
                    }
                    into[gp.Name] = sum / pairs;
                }
            }
            var sw9 = new List<double>(); var sw0 = new List<double>();
            Bv1(9, res.Bv1, sw9, keys.Stream("bv1", 9));
            Bv1(12, res.Bv1b12, null, keys.Stream("bv1", 12));
            Bv1(0, res.Bv1b0, sw0, keys.Stream("bv1", 0));
            res.Bv2Mean = sw9.Average(); res.Bv2Max = sw9.Max(); res.Bv2MeanB0 = sw0.Average();
            res.Bv2Budget = MatchFormulas.WinProbability(m.winProbability, 1.5) - MatchFormulas.WinProbability(m.winProbability, -1.5);

            // ---- BV3: A = B + gap on every lane and phase
            {
                var rnd = keys.Stream("bv3", 5);
                int gi = 0;
                foreach (double gap in new[] { 3.0, 5.0, 10.0 })
                {
                    double se = 0, ss = 0;
                    for (int i = 0; i < pairs; i++)
                    {
                        var b = Gen(rnd, -1, 0, lanes);
                        var a = Shift(b, gap);
                        se += SimMath.EquilibriumValue(m, layout, a, b, out _);
                        double same = 0;
                        foreach (var t in SimMath.Tactics)
                            same += MatchFormulas.EvaluateGame(m, MatchFormulas.EvaluateSide(m, layout, a, t), MatchFormulas.EvaluateSide(m, layout, b, t)).P0;
                        ss += same / 3;
                    }
                    res.Bv3Eq[gi] = se / pairs; res.Bv3Same[gi] = ss / pairs; gi++;
                }
            }

            // ---- BV5: the same lineup at stress 50 -> 20 against an identical opponent at 50 (mood 70, no resolute)
            {
                var rnd = keys.Stream("bv5", 9);
                var d = new List<double>();
                for (int i = 0; i < pairs; i++)
                {
                    var r = new double[3][];
                    for (int k = 0; k < 3; k++) { r[k] = new double[lanes]; for (int l = 0; l < lanes; l++) r[k][l] = 65 + 4 * rnd.NextGaussian(); }
                    SideInput At(double stress)
                    {
                        double f = MatchFormulas.MoodFactor(m.effective, 70) * MatchFormulas.StressFactor(m.effective, stress, 1.0);
                        return Side(r[0].Select(x => x * f).ToArray(), r[1].Select(x => x * f).ToArray(), r[2].Select(x => x * f).ToArray(), null, 70 * f, stress);
                    }
                    var b50 = At(50);
                    d.Add(SimMath.EquilibriumValue(m, layout, At(20), b50, out _) - SimMath.EquilibriumValue(m, layout, At(50), b50, out _));
                }
                res.Bv5Mean = d.Average(); res.Bv5Max = d.Max();
            }

            // ---- GV1: 21 y, potential 65, mood 60, stress 30, main dims 0.775 x potential, 6 points a year on one phase
            {
                var g = new GrowthSystem(cfg.Players, new GrowthPhaseMap(layout));
                var y1 = new List<double>();
                foreach (var lane in cfg.Players.lanes)
                    for (int k = 0; k < 3; k++)
                        foreach (bool focus in new[] { true, false })
                        {
                            var gains = Calibrate(cfg.Players, g, lane.id, k, focus, 3);
                            y1.Add(gains[0]);
                            if (lane.id == "jungle" && k == 0 && focus) res.Gv1JungleE = gains;
                        }
                res.Gv1Min = y1.Min(); res.Gv1Max = y1.Max(); res.Gv1Mean = y1.Average();
            }

            // ---- GV5: each specialty alone on side A of the full example (A invade, B develop)
            {
                var B = MatchFormulas.EvaluateSide(m, layout, Side(BE, BM, BL), MatchTactic.Develop);
                var a0 = Side(AE, AM, AL);
                double g0 = MatchFormulas.EvaluateGame(m, MatchFormulas.EvaluateSide(m, layout, a0, MatchTactic.Invade), B).G0;
                double v0 = SimMath.EquilibriumValue(m, layout, a0, Side(BE, BM, BL), out _);
                foreach (var sp in cfg.Players.specialty.specialties)
                {
                    var hooks = sp.effects.Select(GrowthSystem.ToEffect).ToList();
                    var a1 = Side(AE, AM, AL, hooks);
                    double g1 = MatchFormulas.EvaluateGame(m, MatchFormulas.EvaluateSide(m, layout, a1, MatchTactic.Invade), B).G0;
                    double v1 = SimMath.EquilibriumValue(m, layout, a1, Side(BE, BM, BL), out _);
                    res.Gv5.Add((sp.id, g1 - g0, v1 - v0));
                }
            }
            return res;
        }

        // r = 60 + offset + N(0, 4) per lane per phase (phase-major, as verify5.gen_team); phase -1 = balanced (no offset).
        private static SideInput Gen(KeyedStream rnd, int phase, double bias, int lanes)
        {
            var r = new double[3][];
            for (int k = 0; k < 3; k++)
            {
                double off = phase < 0 ? 0 : (k == phase ? 2 * bias / 3 : -bias / 3);
                r[k] = new double[lanes];
                for (int l = 0; l < lanes; l++) r[k][l] = 60 + off + 4 * rnd.NextGaussian();
            }
            return Side(r[0], r[1], r[2]);
        }

        private static SideInput Shift(SideInput b, double gap)
        {
            var r = b.Ratings.Select(row => row.Select(x => x + gap).ToArray()).ToArray();
            return new SideInput { Ratings = r, Chemistry = b.Chemistry, Command = b.Command, AverageStress = b.AverageStress, AverageResolute = b.AverageResolute, Effects = b.Effects };
        }

        private static void SwingsOf(MatchConfig m, PhaseLayout layout, SideInput a, SideInput b, List<double> into)
        {
            foreach (var tb in SimMath.Tactics)
            {
                var eb = MatchFormulas.EvaluateSide(m, layout, b, tb);
                double mx = double.MinValue, mn = double.MaxValue;
                foreach (var ta in SimMath.Tactics)
                {
                    double p = MatchFormulas.EvaluateGame(m, MatchFormulas.EvaluateSide(m, layout, a, ta), eb).P0;
                    mx = Math.Max(mx, p); mn = Math.Min(mn, p);
                }
                into.Add(mx - mn);
            }
        }

        // verify5.calib: year gains of one phase with 6 single-point segments a year (noise 1), focus dim = the phase's specialty
        // dimension (or its lowest) when <paramref name="focus"/>.
        private static double[] Calibrate(PlayerConfig pc, GrowthSystem g, string lane, int k, bool focus, int years)
        {
            var radar = new Dictionary<string, float[]>();
            foreach (var l in pc.lanes) radar[l.id] = Enumerable.Repeat(l.id == lane ? 0.775f * 65f : 30f, l.dimensions.Length).ToArray();
            var p = new Player(pc, 999001, "GV1", 21, lane, "loyal", "reserved", 65f, 2, 50f, 50f, 60f, 30f, 0, radar, 0f);
            g.InitializeFocus(p);
            var outp = new double[years];
            for (int y = 0; y < years; y++)
            {
                double r0 = PhaseMean(g, p, k);
                for (int s = 0; s < 6; s++)
                {
                    int fd = -1;
                    if (focus)
                    {
                        foreach (var sp in g.Progress(p)) if (sp.Phase == k) { fd = sp.DimensionIndex; break; }
                        if (fd < 0)
                        {
                            var dims = g.Map.PhaseDims(lane, k); fd = dims[0];
                            foreach (int d in dims) if (p.GetDimension(lane, d) < p.GetDimension(lane, fd)) fd = d;
                        }
                    }
                    var t = (TrainingTarget)k;
                    g.ApplyGains(p, g.PointGains(p, t, fd, g.BaseAmount(p, t, 1f, 1f)));
                    var counts = new int[4]; counts[k] = 1;
                    g.UpdateFocus(p, counts);
                }
                outp[y] = PhaseMean(g, p, k) - r0;
                p.AdvanceYear(); // decline only from 27: none here; age + 1
            }
            return outp;
        }

        private static double PhaseMean(GrowthSystem g, Player p, int k)
        {
            var dims = g.Map.PhaseDims(p.MainLane, k);
            double s = 0;
            foreach (int d in dims) s += p.GetDimension(p.MainLane, d);
            return s / dims.Length;
        }
    }
}
