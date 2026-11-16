using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using EsportsManager.Leagues;

namespace EsportsManager.EditorTools.Simulation
{
    /// <summary>
    /// Raw export of a batch as JSON lines (one seed per line; snake_case keys close to sim5's records), so the prototype's own
    /// tools/sim/analyze5.py can be run on the C# results (cross-check of the metric port) or ad-hoc analyses made without a
    /// re-run. Written only when asked (-simRaw dir); never part of the game.
    /// </summary>
    public static class SimExport
    {
        /// <summary>Writes <paramref name="results"/> to <paramref name="path"/> (JSON lines).</summary>
        public static void Write(IEnumerable<SeedResult> results, string path)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using (var f = new StreamWriter(path, false, new UTF8Encoding(false)))
                foreach (var r in results) f.WriteLine(Seed(r));
        }

        private static string N(double v) => double.IsNaN(v) || double.IsInfinity(v) ? "null" : v.ToString("R", CultureInfo.InvariantCulture);
        private static string S(string s) => s == null ? "null" : "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        private static string St(ClubStyle s) => S(SimMetrics.StyleName(s));

        private sealed class Obj
        {
            private readonly StringBuilder _b = new StringBuilder("{"); private bool _first = true;
            public Obj K(string k, string raw) { if (!_first) _b.Append(','); _first = false; _b.Append('"').Append(k).Append("\":").Append(raw); return this; }
            public Obj K(string k, double v) => K(k, N(v));
            public Obj K(string k, long v) => K(k, v.ToString(CultureInfo.InvariantCulture));
            public Obj K(string k, bool v) => K(k, v ? "true" : "false");
            public override string ToString() => _b.ToString() + "}";
        }

        private static string Arr<T>(IEnumerable<T> xs, Func<T, string> f)
        {
            var b = new StringBuilder("[");
            bool first = true;
            foreach (var x in xs) { if (!first) b.Append(','); first = false; b.Append(f(x)); }
            return b.Append(']').ToString();
        }

        private static string Seed(SeedResult r)
        {
            var o = new Obj().K("seed", r.Seed).K("offers", Arr(r.OfferClubs, x => x.ToString(CultureInfo.InvariantCulture))).K("warm_ok", r.WarmupsIdentical)
                .K("y0", League(r.Y0, true)).K("allai", Arr(r.AllAi, y => League(y, true)))
                .K("samples", Arr(r.Samples, s => "[" + N(s.AE) + "," + N(s.AM) + "," + N(s.AL) + "," + N(s.BE) + "," + N(s.BM) + "," + N(s.BL) + "," + N(s.V) + "," + N(s.Swing) + "]"))
                .K("champs", Arr(r.Champs, c => "[" + c.Year + "," + c.Club + "," + St(c.Style) + "]"))
                .K("style_hist", "{" + string.Join(",", ToList(r.StyleHist, kv => "\"" + kv.Key + "\":" + Arr(kv.Value, e => "[" + e.Year + "," + St(e.From) + "," + St(e.To) + "]"))) + "}")
                .K("runs", Arr(r.Runs.Values, Run)).K("ms", r.Ms);
            return o.ToString();
        }

        private static List<string> ToList<TK, TV>(Dictionary<TK, TV> d, Func<KeyValuePair<TK, TV>, string> f) { var l = new List<string>(); foreach (var kv in d) l.Add(f(kv)); return l; }

        private static string League(LeagueYear y, bool withReneg)
        {
            if (y == null) return "null";
            return new Obj().K("year", y.Year).K("champ", y.Champ).K("champ_style", St(y.ChampStyle)).K("WI", y.WI).K("league_pop", y.LeaguePop)
                .K("fire", y.FireSales).K("loans", y.Loans)
                .K("clubs", Arr(y.Clubs, c => new Obj().K("id", c.Id).K("is_player", c.IsPlayer).K("style", St(c.StyleAfter)).K("style_finals", St(c.StyleAtFinals))
                    .K("label", c.Label == null ? "null" : St(c.Label.Value)).K("star_lead", c.StarLead).K("power", c.Power).K("raw", c.Raw).K("chem", c.Chem).K("mood", c.Mood)
                    .K("stress", c.Stress).K("debt", c.Debt).K("loan", c.Loan).K("fin", c.Fin).K("nspec_players", c.NSpecPlayers).K("roster", c.Roster).K("funds", c.Funds)
                    .K("income", c.Income).K("wages", c.Wages).K("inc_prize", c.Prizes).K("sp", c.Sp).K("live", c.Live).K("biz", c.Biz).K("ev_in", c.EvIn).K("ev_out", c.EvOut)
                    .K("floor", c.Floor).K("tp", c.Tp).K("segs", c.Segs).ToString()))
                .K("xlog", Window(y.Window, withReneg)).ToString();
        }

        private static string Window(WindowLog w, bool withReneg)
        {
            if (w == null) return "null";
            var o = new Obj().K("year", w.Year).K("R_league", w.R).K("WI_before", w.WiBefore).K("WI", w.WiAfter)
                .K("reneg_asked", w.RenegAsked).K("reneg_agree", w.RenegAgreed).K("renewed", w.Renewed).K("released", w.Released)
                .K("poach_offers", w.PoachOffers).K("poach_acc", w.PoachAccepted).K("poach_ret", w.PoachRetained).K("ai_ai_poach", w.AiAiPoach).K("ai_ai_listed", w.AiAiListed)
                .K("lots", w.Lots).K("lots_youth", w.LotsYouth).K("lots_free", w.LotsFree).K("lots_listed", w.LotsListed).K("sold", w.Sold).K("sold_youth", w.SoldYouth)
                .K("sold_free", w.SoldFree).K("sold_listed", w.SoldListed).K("unsold", w.Unsold).K("lot_ai_bidders", w.LotAiBidders).K("forced", w.ForcedListings)
                .K("sold_price_youth", w.SoldPriceYouth).K("sold_price_free", w.SoldPriceFree).K("sold_price_listed", w.SoldPriceListed)
                .K("sold_youth_pot", w.SoldYouthPotSum).K("sold_youth_n", w.SoldYouthN).K("sold_youth_price", w.SoldYouthPriceSum)
                .K("scouted", w.Scouted).K("scout_talent", w.ScoutTalent).K("scout_pot_sum", w.ScoutPotSum)
                .K("choice_auction", w.ChoiceAuction).K("choice_scout", w.ChoiceScout).K("choice_sell", w.ChoiceSell).K("choice_skip", w.ChoiceSkip)
                .K("retired", w.Retired).K("resigned", w.Resigned).K("n_players", w.NPlayers).K("n_free", w.NFree).K("n_signed", w.NSigned)
                .K("spec_signed", w.SpecSigned).K("spec_signed_train", w.SpecSignedTrain);
            if (withReneg) o.K("reneg", Arr(w.Reneg, Reneg));
            return o.ToString();
        }

        private static string Reneg(RenegSample q) => "[" + q.Club + "," + q.Current + "," + q.Market + "," + N(q.Ratio) + "," + N(q.Honor) + "," + q.Specs + "," + q.Age + ","
            + N(q.Gap0) + "," + N(q.BaseF) + "," + N(q.BonusF) + "," + N(q.WiF) + "," + (q.Agreed ? 1 : 0) + "]";

        private static string Run(BotRun run)
        {
            return new Obj().K("bot", S(run.Bot)).K("offer", S(run.Offer.ToString().ToLowerInvariant())).K("cid", run.ClubId)
                .K("fired", Arr(run.Firings, f => "[" + f.Year + "," + f.Seg + "," + f.From + "," + f.To + "]")).K("invalid", run.InvalidPlans).K("fallbacks", run.WindowFallbacks)
                .K("note", S(run.Note)).K("years", Arr(run.Years, y => Year(y, run.ClubId))).ToString();
        }

        private static string Year(PlayerYear y, int cid)
        {
            if (y == null) return "null";
            var mine = new List<RenegSample>();
            if (y.Xlog != null) foreach (var q in y.Xlog.Reneg) if (q.Club == cid) mine.Add(q);
            return new Obj().K("year", y.Year).K("fin", y.Fin).K("champ", y.Champ).K("places", Arr(y.Places, p => p.ToString(CultureInfo.InvariantCulture)))
                .K("funds_start", y.FundsStart).K("funds", y.Funds).K("trace", Arr(y.Trace, t => t.ToString(CultureInfo.InvariantCulture)))
                .K("sp", y.Sp).K("live", y.Live).K("biz", y.Biz).K("prize", y.Prize).K("ev_in", y.EvIn).K("ev_out", y.EvOut).K("income", y.Income).K("wages", y.Wages)
                .K("wb_start", y.WbStart).K("wb_end", y.WbEnd).K("fire", y.Fire).K("chem", y.Chem).K("mood", y.Mood).K("stress", y.Stress).K("sat", y.Sat)
                .K("ai_chem", y.AiChem).K("ai_mood", y.AiMood).K("power", y.Power).K("S", Arr(y.S, N)).K("raw", y.Raw).K("ai_raw", y.AiRaw)
                .K("ph_gain", y.PhGain).K("st_gain", y.StGain).K("nspec_st", y.NSpecSt).K("nspec", y.NSpec).K("nspec_train", y.NSpecTrain)
                .K("tp", y.Tp).K("tE", y.TE).K("tM", y.TM).K("tL", y.TL).K("tC", y.TC).K("rest", y.Rest).K("sp_att", y.SpAtt).K("sp_succ", y.SpSucc)
                .K("rank_np", y.RankNp).K("roster", y.Roster).K("fat_segs", y.FatSegs).K("poach_recv", y.PoachRecv).K("poach_made", y.PoachMade)
                .K("poach_lost", y.PoachLost).K("poach_retained", y.PoachRetained).K("bought", y.Bought).K("choice", S(y.Choice))
                .K("xlog", Window(y.Xlog, false)).K("reneg_mine", Arr(mine, Reneg)).ToString();
        }
    }
}
