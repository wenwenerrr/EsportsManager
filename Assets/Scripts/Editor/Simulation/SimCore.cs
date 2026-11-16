using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using EsportsManager.Events;
using EsportsManager.Growth;
using EsportsManager.Leagues;
using EsportsManager.Matches;
using EsportsManager.Players;
using EsportsManager.Segments;
using EsportsManager.Teams;

namespace EsportsManager.EditorTools.Simulation
{
    // =====================================================================================================================
    // Story 014 headless balance simulator (production/epics/esports-manager/story-014-headless-simulator.md; the six GDDs'
    // "平衡验证" sections; C# port of tools/sim/sim5.py fixG). It runs the REAL game code -- LeagueWorld (generation, warm-up,
    // offers, takeover, segment pipeline, SeasonFlow events, self-rescue), TransferWindow (every player decision through its
    // public API) and LeagueAi -- with the player club driven by the prototype's strategy bots (SimBots.cs). Every draw is keyed
    // by the world (league.md 随机数) and each worker thread parses its own configs, so a seed's result never depends on the
    // thread schedule. Records mirror sim5.club_year_record / league_year_record so SimMetrics can port analyze5.py one to one.
    // =====================================================================================================================

    /// <summary>Config variants of a batch (all applied in memory; Assets/Data is never written).</summary>
    public enum SimVariant
    {
        /// <summary>The shipped Assets/Data configs.</summary>
        Shipped = 0,
        /// <summary>Shipped, but the wage index frozen at 1.0 (economy wi_kappa = 0): the R_ref measurement (economy F3).</summary>
        WiFrozen = 1,
        /// <summary>Shipped with the knobs that changed since fixG set back to fixG (s 0.25, kappa_s 0.03, 1 poach offer, 7 youth, scout t_max 0.05): port check.</summary>
        FixGParity = 2,
        /// <summary>Experiment: economy honor_factor 0.4 (rev 2 value) instead of 0.7.</summary>
        XHonor04 = 3,
        /// <summary>Experiment: opening salaries at the full signing salary (opening_salary_factor 1.0 instead of 0.85).</summary>
        XOpenSalary1 = 4,
        /// <summary>Experiment: AI cash floor base 2 segments of wages instead of 3 (floor = (2 + 3 x frugal + offset) x W).</summary>
        XFloor2 = 5,
        /// <summary>Experiment: wage-index reference R_ref = 0.931 (this story's WI-frozen measurement) instead of 0.942.</summary>
        XWiRef0931 = 6,
        /// <summary>Experiment: R_ref = 1.0 (the wage index pulls the league to break even instead of a ~6% yearly deficit).</summary>
        XWiRef100 = 7,
        /// <summary>Experiment: opening salaries x1.0 and R_ref 1.0.</summary>
        XOpen1WiRef100 = 8,
        /// <summary>Experiment: opening salaries x1.0 and honor factor 0.55.</summary>
        XOpen1Honor055 = 9,
        /// <summary>Experiment: opening salaries x1.0, honor factor 0.55 and R_ref 1.0.</summary>
        XOpen1Honor055WiRef100 = 10,
        /// <summary>Experiment: honor factor 0.4 and R_ref 1.0.</summary>
        XHonor04WiRef100 = 11,
        /// <summary>Long-horizon experiment: wage index reacts five times slower (wi_kappa 0.05).</summary>
        XLKappa005 = 12,
        /// <summary>Long-horizon experiment: flatter win probability (win_probability.k 12).</summary>
        XLWinK12 = 13,
        /// <summary>Long-horizon experiment: shorter finals series (semi best of 3, final best of 5).</summary>
        XLFinalsShort = 14,
        /// <summary>Long-horizon experiment: wi_kappa 0.05, k 12 and the shorter finals together.</summary>
        XLAll = 15,
    }

    /// <summary>The raw JSON texts of the six configs (read once, parsed per worker).</summary>
    public sealed class SimTexts
    {
        /// <summary>JSON texts.</summary>
        public string Player, Team, Segment, Match, Event, League;

        /// <summary>Reads Assets/Data (or <paramref name="dataDir"/>).</summary>
        public static SimTexts Load(string dataDir = "Assets/Data")
        {
            string R(string f) => File.ReadAllText(Path.Combine(dataDir, f));
            return new SimTexts
            {
                Player = R("player_config.json"), Team = R("team_config.json"), Segment = R("segment_config.json"),
                Match = R("match_config.json"), Event = R("event_config.json"), League = R("league_config.json"),
            };
        }
    }

    /// <summary>One worker's own config objects (never shared between threads).</summary>
    public sealed class SimConfigs
    {
        /// <summary>Parsed configs.</summary>
        public PlayerConfig Players; public TeamConfig Team; public SegmentConfig Segment; public MatchConfig Match; public EventConfig Events; public LeagueConfig League;
        /// <summary>The variant applied.</summary>
        public SimVariant Variant;

        /// <summary>Parses the texts (call on the main thread: the loaders use JsonUtility) and applies the variant.</summary>
        public static SimConfigs Parse(SimTexts t, SimVariant v)
        {
            var players = PlayerConfigLoader.FromJson(t.Player);
            var c = new SimConfigs
            {
                Players = players, Team = TeamConfigLoader.FromJson(t.Team), Segment = SegmentConfigLoader.FromJson(t.Segment),
                Match = MatchConfigLoader.FromJson(t.Match), Events = EventConfigLoader.FromJson(t.Event, players),
                League = LeagueConfigLoader.FromJson(t.League), Variant = v,
            };
            switch (v)
            {
                case SimVariant.WiFrozen:
                    c.League.economy.wiKappa = 0f;
                    break;
                case SimVariant.FixGParity:
                    c.Match.cycle.strength = 0.25;          // fixG s_cyc
                    c.Match.effective.stressFactor = 0.03;  // fixG kappa_s
                    c.League.transfer.poachOffersPerClub = 1;
                    c.League.talent.youthCount = 7;
                    c.League.talent.scoutT1 = 0.2f;
                    c.League.talent.scoutTMax = 0.05f;
                    break;
                case SimVariant.XHonor04: c.League.economy.honorFactor = 0.4f; break;
                case SimVariant.XOpenSalary1: c.League.generation.openingSalaryFactor = 1.0f; break;
                case SimVariant.XFloor2: c.League.ai.floorBase = 2f; break;
                case SimVariant.XWiRef0931: c.League.economy.wiRef = 0.931f; break;
                case SimVariant.XWiRef100: c.League.economy.wiRef = 1.0f; break;
                case SimVariant.XOpen1WiRef100: c.League.generation.openingSalaryFactor = 1.0f; c.League.economy.wiRef = 1.0f; break;
                case SimVariant.XOpen1Honor055: c.League.generation.openingSalaryFactor = 1.0f; c.League.economy.honorFactor = 0.55f; break;
                case SimVariant.XOpen1Honor055WiRef100: c.League.generation.openingSalaryFactor = 1.0f; c.League.economy.honorFactor = 0.55f; c.League.economy.wiRef = 1.0f; break;
                case SimVariant.XHonor04WiRef100: c.League.economy.honorFactor = 0.4f; c.League.economy.wiRef = 1.0f; break;
                case SimVariant.XLKappa005: c.League.economy.wiKappa = 0.05f; break;
                case SimVariant.XLWinK12: c.Match.winProbability.k = 12; break;
                case SimVariant.XLFinalsShort: c.Match.format.finalsSemiBestOf = 3; c.Match.format.finalsFinalBestOf = 5; break;
                case SimVariant.XLAll: c.League.economy.wiKappa = 0.05f; c.Match.winProbability.k = 12; c.Match.format.finalsSemiBestOf = 3; c.Match.format.finalsFinalBestOf = 5; break;
            }
            return c;
        }

        /// <summary>A new league for a seed (year 0, nothing played).</summary>
        public LeagueWorld NewWorld(long seed) => new LeagueWorld(Players, Team, Segment, Match, Events, League, seed);
    }

    /// <summary>What one batch runs.</summary>
    public sealed class SimOptions
    {
        /// <summary>Bots (SimBot.All by default).</summary>
        public List<string> Bots = new List<string>(SimBot.All);
        /// <summary>Job offers played.</summary>
        public List<OfferTier> Offers = new List<OfferTier> { OfferTier.Strong, OfferTier.Mid, OfferTier.Weak };
        /// <summary>Played years after the warm-up (story: 3).</summary>
        public int PlayYears = 3;
        /// <summary>Years of the all-AI league after the warm-up (TV1 / LV / XV: 5).</summary>
        public int LeagueYears = 5;
        /// <summary>Record full-system cycle samples in the all-AI league.</summary>
        public bool Samples = true;
        /// <summary>Worker threads (0 = processors - 1).</summary>
        public int Workers = 0;
    }

    // --------------------------------------------------------------------------------------------------- records

    /// <summary>One renegotiation request with its multiplicative decomposition (extra measurement: first-window ask ratios).</summary>
    public sealed class RenegSample
    {
        /// <summary>Club, current salary, market salary, market / current.</summary>
        public int Club; public long Current, Market; public double Ratio;
        /// <summary>Honor and specialties at the request, age, starter at the request window.</summary>
        public float Honor; public int Specs; public int Age;
        /// <summary>Factors (NaN when the year-start snapshot is missing): market / current = Gap0 x Base x Bonus x Wi.</summary>
        public double Gap0 = double.NaN, BaseF = double.NaN, BonusF = double.NaN, WiF = double.NaN;
        /// <summary>True when the club agreed.</summary>
        public bool Agreed;
    }

    /// <summary>One player leaving a club for money, or a listing that found no buyer (economy EV8, transfer XV5).</summary>
    public sealed class SaleRec
    {
        /// <summary>Seller and buyer (-1 = the league / nobody).</summary>
        public int Seller, Buyer;
        /// <summary>auction, unsold (listed, no bid), free, free-after (after an unsold listing), league, poach.</summary>
        public string Channel;
        /// <summary>Price paid (0 for unsold).</summary>
        public long Price;
        /// <summary>F4 value when the window closed; value at the first season start with the seller (NaN = unknown).</summary>
        public double Value, ValueJoin = double.NaN;
        /// <summary>Whole seasons started with the seller; age at the sale.</summary>
        public int YearsAtClub, Age;
        /// <summary>True for a retiree his club chose to sell.</summary>
        public bool Retiree;
    }

    /// <summary>A rookie from national scouting, as the window closed.</summary>
    public struct ScoutRec
    {
        /// <summary>Club and age.</summary>
        public int Club, Age;
        /// <summary>Yearly salary and the salary a free signing would ask (market).</summary>
        public long Salary; public double Market;
        /// <summary>True potential and main-lane rating.</summary>
        public double Potential, Rating;
    }

    /// <summary>One transfer window of the league (sim5 lg.log[year] after transfer_window).</summary>
    public sealed class WindowLog
    {
        /// <summary>Every sale and unsold listing of the window (long-horizon report).</summary>
        public List<SaleRec> Sales = new List<SaleRec>();
        /// <summary>Scouted rookies of the window.</summary>
        public List<ScoutRec> Scouts = new List<ScoutRec>();
        /// <summary>Window year.</summary>
        public int Year;
        /// <summary>F3 league ratio of the ended year and the wage index before / after.</summary>
        public double R, WiBefore, WiAfter;
        /// <summary>Step counts.</summary>
        public int RenegAsked, RenegAgreed, Renewed, Released, PoachOffers, PoachAccepted, PoachRetained, AiAiPoach, AiAiListed;
        /// <summary>Auction counts.</summary>
        public int Lots, LotsYouth, LotsFree, LotsListed, Sold, SoldYouth, SoldFree, SoldListed, Unsold, LotAiBidders, ForcedListings;
        /// <summary>Auction prices / youth potential.</summary>
        public double SoldPriceYouth, SoldPriceFree, SoldPriceListed, SoldYouthPotSum, SoldYouthPriceSum;
        /// <summary>Youth sold (sum basis).</summary>
        public int SoldYouthN;
        /// <summary>Scouting.</summary>
        public int Scouted, ScoutTalent; public double ScoutPotSum;
        /// <summary>Hub counts (rev 4, all clubs): clubs that bid at auction / scouted / listed or sold on the free market / did none of these.</summary>
        public int ChoiceAuction, ChoiceScout, ChoiceSell, ChoiceSkip;
        /// <summary>Retired (incl. pool-cap removals), re-signed.</summary>
        public int Retired, Resigned;
        /// <summary>Unsold listed players auto-sold to the league (transfer.md 6, 2026-10-30) / kept by the roster guard; the player club's share.</summary>
        public int UnsoldSales, UnsoldKept, UnsoldSalesPlayer; public double UnsoldSalesValue;
        /// <summary>League size after the window.</summary>
        public int NPlayers, NFree, NSigned, SpecSigned, SpecSignedTrain;
        /// <summary>Renegotiation requests (always empty since economy rev 4: no in-contract renegotiation; kept for the report shape).</summary>
        public List<RenegSample> Reneg = new List<RenegSample>();
    }

    /// <summary>One club at the end of a year (sim5 league_year_record clubs[]).</summary>
    public sealed class ClubYearStats
    {
        /// <summary>Club id and whether it is the player club.</summary>
        public int Id; public bool IsPlayer;
        /// <summary>Style at the finals and after the style evaluation; visible label; star-lane lead.</summary>
        public ClubStyle StyleAtFinals, StyleAfter; public ClubStyle? Label; public float StarLead;
        /// <summary>Mean S, mean starter R_main, per-segment means of chemistry / starter mood / starter stress.</summary>
        public double Power, Raw, Chem, Mood, Stress;
        /// <summary>Debt at year end, loan taken this year.</summary>
        public long Debt, Loan;
        /// <summary>Overall place (finals order, then qualification order).</summary>
        public int Fin;
        /// <summary>Players with a specialty, roster size.</summary>
        public int NSpecPlayers, Roster;
        /// <summary>Money (yuan): funds at year end, ledger income / wages / prizes, income parts.</summary>
        public long Funds, Income, Wages, Prizes, Sp, Live, Biz, EvIn, EvOut;
        /// <summary>AI cash floor (league F2) at year end, yuan; training points and segments of the year.</summary>
        public double Floor; public int Tp, Segs;
        /// <summary>Media invitations of the year (economy.md 媒体邀约): offered / accepted / declined, income of the accepted ones.</summary>
        public int MediaOffered, MediaAccepted, MediaDeclined; public long MediaIncome;
        /// <summary>True when the club was the reigning finals champion during this year (won the previous year's finals).</summary>
        public bool Defending;
    }

    /// <summary>One league year (sim5 league_year_record + its window log).</summary>
    public sealed class LeagueYear
    {
        /// <summary>Year (0 = warm-up).</summary>
        public int Year;
        /// <summary>All clubs (id order).</summary>
        public List<ClubYearStats> Clubs = new List<ClubYearStats>();
        /// <summary>Finals champion and its style at the finals.</summary>
        public int Champ; public ClubStyle ChampStyle;
        /// <summary>Wage index in force during the year.</summary>
        public double WI;
        /// <summary>League popularity at year end.</summary>
        public double LeaguePop;
        /// <summary>In-season fire sales and league loans (count of club-segments with a new loan).</summary>
        public int FireSales, Loans;
        /// <summary>The window that followed.</summary>
        public WindowLog Window;
    }

    /// <summary>The player club in one played year (sim5 club_year_record).</summary>
    public sealed class PlayerYear
    {
        /// <summary>Year (1..3).</summary>
        public int Year;
        /// <summary>Overall place, finals champion id, places of spring / summer / finals.</summary>
        public int Fin, Champ; public int[] Places = new int[3];
        /// <summary>Funds at year start / end and after each of the 12 steps (segment + its event + self-rescue).</summary>
        public long FundsStart, Funds; public List<long> Trace = new List<long>();
        /// <summary>Income parts, totals (ledger), transfer money.</summary>
        public long Sp, Live, Biz, Prize, EvIn, EvOut, Income, Wages;
        /// <summary>Wage bill at year start / end.</summary>
        public long WbStart, WbEnd;
        /// <summary>Fire sales this year.</summary>
        public int Fire;
        /// <summary>Per-segment means: chemistry, starter mood, starter stress, salary satisfaction; same for the 7 AI clubs.</summary>
        public double Chem, Mood, Stress, Sat, AiChem, AiMood;
        /// <summary>Mean S, S per phase, mean starter R_main, mean of the AI clubs' starter R_main.</summary>
        public double Power, Raw, AiRaw; public double[] S = new double[3];
        /// <summary>Season phase-rating gain of the roster / starters (main lane; players rostered at year start).</summary>
        public double PhGain, StGain;
        /// <summary>Specialties: starters, roster, roster from training.</summary>
        public int NSpecSt, NSpec, NSpecTrain;
        /// <summary>Training points (all / early / mid / late / command), rest points, sponsor attempts / successes.</summary>
        public int Tp, TE, TM, TL, TC, Rest, SpAtt, SpSucc;
        /// <summary>Rank of non-prize income among the 8 clubs (1 = highest).</summary>
        public int RankNp;
        /// <summary>Roster size at year end; segments with at least one media invitation.</summary>
        public int Roster, FatSegs;
        /// <summary>Club managed at the end of the season (differs from the run's first club after a firing).</summary>
        public int ClubId;
        /// <summary>True when the club was the reigning finals champion during this year.</summary>
        public bool Defending;
        /// <summary>Media invitations offered / accepted / declined this year, income of the accepted ones.</summary>
        public int MediaOffered, MediaAccepted, MediaDeclined; public long MediaIncome;
        /// <summary>Crisis segments (checks that ended in a crisis), chip-in events and their money this year.</summary>
        public int CrisisSegs, ChipIns; public long ChipInAmount;
        /// <summary>True when the manager was fired this year; false when he no longer managed the club in that year's window (fired at the finals).</summary>
        public bool Fired, ManagedWindow = true;
        /// <summary>The player's listed players auto-sold to the league after going unsold in that window.</summary>
        public int UnsoldSold;
        /// <summary>The player club's window (poach offers received / made / lost / retained, lots bought, three-choice).</summary>
        public int PoachRecv, PoachMade, PoachLost, PoachRetained, Bought; public string Choice = "none";
        /// <summary>The league window log of that year.</summary>
        public WindowLog Xlog;
        /// <summary>Bench player-segments, their mood sum and the ones at mood 0 / at most 10 (playtest 2026-11-05).</summary>
        public long BenchN, BenchZero, BenchLow; public double BenchMood;
    }

    /// <summary>One (offer, bot) run.</summary>
    public sealed class BotRun
    {
        /// <summary>Bot id and offer.</summary>
        public string Bot; public OfferTier Offer;
        /// <summary>The taken club.</summary>
        public int ClubId;
        /// <summary>Played years (index 0 = year 1). A firing does not end the run: the bot takes a dismissal offer and goes on.</summary>
        public List<PlayerYear> Years = new List<PlayerYear>();
        /// <summary>Firings (economy.md 财务危机与解雇): year, 0-based segment of the check, club fired from, club taken next.</summary>
        public List<Firing> Firings = new List<Firing>();
        /// <summary>Year of the first firing (1..), 0 = never.</summary>
        public int FiredYear => Firings.Count > 0 ? Firings[0].Year : 0;
        /// <summary>Crises started / resolved (funds back to >= 0) / segments in crisis; chip-in events and money; self-rescue sales.</summary>
        public int CrisisStarts, CrisisResolved, CrisisSegments, ChipIns, FireSales; public long ChipInAmount;
        /// <summary>League state hash at the end (determinism).</summary>
        public string Hash;
        /// <summary>Diagnostics: bot plans the runner refused (should be 0), windows handed to the AI because the bot was stuck.</summary>
        public int InvalidPlans, WindowFallbacks;
        /// <summary>Why the first plan was refused / the first window fell back (empty when none).</summary>
        public string Note = "";
    }

    /// <summary>One dismissal of the bot's manager.</summary>
    public struct Firing
    {
        /// <summary>Year, 0-based segment of the check, club fired from, club taken over next (-1 = none: the run ended first).</summary>
        public int Year, Seg, From, To;
    }

    /// <summary>A full-system cycle sample (sim5 record_sample): S of both sides, maximin p of A, A's largest own-tactic swing.</summary>
    public struct CycleSample
    {
        /// <summary>S_E, S_M, S_L of A and B.</summary>
        public double AE, AM, AL, BE, BM, BL;
        /// <summary>Equilibrium value and swing.</summary>
        public double V, Swing;
    }

    /// <summary>Extra measurements of one seed (all-AI league years 1..5 unless stated).</summary>
    public sealed class SeedExtras
    {
        /// <summary>Mood histograms (bin 0 = exactly 0, then (0,10], (10,20] ... (90,100]) of bench players / starters, per club-segment.</summary>
        public long[] BenchHist = new long[11], StarterHist = new long[11];
        /// <summary>Sum and count of bench / starter moods.</summary>
        public double BenchSum, StarterSum; public long BenchN, StarterN;
        /// <summary>Bench mood by consecutive bench segments: buckets 1-2, 3-5, 6-11, 12+ (sum / count).</summary>
        public double[] StreakSum = new double[4]; public long[] StreakN = new long[4];
        /// <summary>Year-end labels: club-years and Star labels (all-AI years 1..5 / warm-up), and the star-lane leads.</summary>
        public int LabelYears, StarLabels, LabelYearsY0, StarLabelsY0; public List<float> StarLeads = new List<float>();
    }

    /// <summary>Everything one seed produced (sim5 run_seed output).</summary>
    public sealed class SeedResult
    {
        /// <summary>Seed.</summary>
        public long Seed;
        /// <summary>Offered club ids (strong, mid, weak).</summary>
        public int[] OfferClubs = new int[3];
        /// <summary>Warm-up year and the all-AI league years 1..LeagueYears.</summary>
        public LeagueYear Y0; public List<LeagueYear> AllAi = new List<LeagueYear>();
        /// <summary>Full-system cycle samples of the all-AI league.</summary>
        public List<CycleSample> Samples = new List<CycleSample>();
        /// <summary>All-AI finals champions (year, club, style at the finals).</summary>
        public List<(int Year, int Club, ClubStyle Style)> Champs = new List<(int, int, ClubStyle)>();
        /// <summary>Style switches of the all-AI league at the end (club id -> list of (year, from, to)).</summary>
        public Dictionary<int, List<StyleChange>> StyleHist = new Dictionary<int, List<StyleChange>>();
        /// <summary>Bot runs.</summary>
        public Dictionary<(OfferTier, string), BotRun> Runs = new Dictionary<(OfferTier, string), BotRun>();
        /// <summary>All-AI league hash at the end; true when every bot world's warm-up matched the all-AI warm-up.</summary>
        public string AllAiHash; public bool WarmupsIdentical = true;
        /// <summary>Extra measurements.</summary>
        public SeedExtras Extras = new SeedExtras();
        /// <summary>Wall-clock milliseconds.</summary>
        public double Ms;
    }

    // --------------------------------------------------------------------------------------------------- runner

    /// <summary>Runs seeds (one world per run, keyed randomness) and batches of seeds on worker threads.</summary>
    public static class SimRunner
    {
        /// <summary>Segments per year of the shipped calendar (read from the world at run time; this is only the record size hint).</summary>
        private const int TraceHint = 12;

        /// <summary>
        /// Runs <paramref name="seeds"/> on worker threads (each with its own configs, parsed here on the calling thread) and returns
        /// the results in seed order. <paramref name="progress"/> gets (done, total) on the calling thread.
        /// </summary>
        public static List<SeedResult> RunBatch(SimTexts texts, SimVariant variant, IList<long> seeds, SimOptions opt, Action<int, int> progress = null)
        {
            int workers = opt.Workers > 0 ? opt.Workers : Math.Max(1, Environment.ProcessorCount - 1);
            workers = Math.Min(workers, Math.Max(1, seeds.Count));
            var cfgs = new SimConfigs[workers];
            for (int i = 0; i < workers; i++) cfgs[i] = SimConfigs.Parse(texts, variant);
            var results = new SeedResult[seeds.Count];
            int next = -1, done = 0;
            Exception failure = null;
            var threads = new List<Thread>();
            for (int wi = 0; wi < workers; wi++)
            {
                var cfg = cfgs[wi];
                var th = new Thread(() =>
                {
                    while (true)
                    {
                        int i = Interlocked.Increment(ref next);
                        if (i >= seeds.Count || failure != null) return;
                        try { results[i] = RunSeed(cfg, seeds[i], opt); }
                        catch (Exception e) { failure = new Exception("seed " + seeds[i] + ": " + e, e); return; }
                        Interlocked.Increment(ref done);
                    }
                }, 16 * 1024 * 1024) { IsBackground = true, Name = "sim-" + wi };
                threads.Add(th);
                th.Start();
            }
            // progress is reported on the calling (main) thread: Unity UI calls are not allowed from the workers
            while (threads.Any(t => t.IsAlive)) { threads.First(t => t.IsAlive).Join(250); progress?.Invoke(Volatile.Read(ref done), seeds.Count); }
            if (failure != null) throw failure;
            return results.ToList();
        }

        /// <summary>
        /// One seed (sim5 run_seed): the warm-up and LeagueYears all-AI years in one world, then for every offer x bot a fresh world
        /// of the same seed (warm-up replayed, identical by the keyed randomness: checked against the all-AI warm-up hash), the
        /// takeover and PlayYears years with the bot.
        /// </summary>
        public static SeedResult RunSeed(SimConfigs cfg, long seed, SimOptions opt)
        {
            var sw = Stopwatch.StartNew();
            var res = new SeedResult { Seed = seed };
            var w = cfg.NewWorld(seed);
            var rec = new Recorder(w, res.Extras, true);
            res.Y0 = PlayYear(w, null, rec, opt.Samples ? res : null).League;
            w.MakeOffers();
            string warmHash = w.StateHash();
            for (int k = 0; k < 3; k++) res.OfferClubs[k] = w.Offers[k].ClubId;
            for (int y = 1; y <= opt.LeagueYears; y++)
            {
                var yo = PlayYear(w, null, rec, opt.Samples ? res : null);
                res.AllAi.Add(yo.League);
            }
            foreach (var c in w.Clubs) res.StyleHist[c.Id] = new List<StyleChange>(c.StyleHistory);
            res.AllAiHash = w.StateHash();

            foreach (var tier in opt.Offers)
                foreach (var botId in opt.Bots)
                {
                    var bw = cfg.NewWorld(seed);
                    bw.RunWarmUp();
                    if (bw.StateHash() != warmHash) res.WarmupsIdentical = false;
                    var offer = bw.Offers[(int)tier];
                    var me = bw.TakeOver(offer, bw.Clubs[offer.ClubId].Name);
                    var bot = SimBot.Create(botId);
                    if (bot.IsAi) bw.AutopilotPlayer = true;
                    var run = new BotRun { Bot = botId, Offer = tier, ClubId = me.Id };
                    var car = new Career { Bot = bot, Me = me, Run = run };
                    var brec = new Recorder(bw, null, false);
                    for (int y = 1; y <= opt.PlayYears; y++)
                    {
                        var yo = PlayYear(bw, car, brec, null);
                        run.Years.Add(yo.Player);
                    }
                    run.Hash = bw.StateHash();
                    run.InvalidPlans = bot.InvalidPlans;
                    run.WindowFallbacks = bot.WindowFallbacks;
                    run.Note = (bot.FirstError ?? "") + (bot.FirstWindowNote != null ? " | " + bot.FirstWindowNote : "");
                    res.Runs[(tier, botId)] = run;
                }
            res.Ms = sw.Elapsed.TotalMilliseconds;
            return res;
        }

        /// <summary>The outputs of one year.</summary>
        public sealed class YearOut
        {
            /// <summary>League view (all clubs) and the player club's record (null without a player club).</summary>
            public LeagueYear League; public PlayerYear Player;
        }

        /// <summary>
        /// The bot's career: the club it manages now (it changes after a firing), the bot and its run record. After a dismissal the
        /// bot takes the first (strongest) of the dismissal offers, like a player who wants the best remaining club.
        /// </summary>
        public sealed class Career
        {
            /// <summary>Bot, club managed now, run record.</summary>
            public SimBot Bot; public Club Me; public BotRun Run;
            /// <summary>Firings this year (reset by PlayYear) and whether one happened at the finals (the window is then the AI's).</summary>
            internal bool FiredThisYear, FiredAtFinals;
        }

        // Per-club accumulators of one year.
        private sealed class ClubAcc
        {
            public double Chem, Mood, Stress, Sat; public int Segs, SatN;
            public long Sp, Live, Biz, EvIn, EvOut;
            public int Tp, TE, TM, TL, TC, Rest, SpAtt, SpSucc, FatSegs, Fire;
            public int MediaOff, MediaAcc, MediaDec; public long MediaInc;
            public long LoanStart, FundsStart, WbStart; public bool Defending;
            public readonly List<long> Trace = new List<long>(TraceHint);
        }

        /// <summary>
        /// Plays one year of <paramref name="w"/> (12 segments, their events, then the transfer window). With a career the bot plans
        /// and decides for its club; a firing (economy.md 财务危机与解雇) is recorded and the bot takes a dismissal offer at once
        /// (mid-season) or after the window (fired at the finals: the window is the AI's). Records the league year at the finals
        /// (before the year roll) and the window after it closes; the player record describes the club managed at the finals.
        /// </summary>
        public static YearOut PlayYear(LeagueWorld w, Career car, Recorder rec, SeedResult samples)
        {
            int year = w.Year;
            var sf = w.Season;
            int n = w.Clubs.Count, segs = w.SegmentsPerYear;
            var acc = new ClubAcc[n];
            for (int i = 0; i < n; i++)
            {
                var c = w.Clubs[i];
                acc[i] = new ClubAcc { LoanStart = c.LoanTaken, FundsStart = c.Team.Funds, WbStart = TransferWindow.WageBill(c), Defending = c.LastYearFinalsPlace == 1 };
            }
            rec.YearStart();
            var output = new YearOut();
            int fireSales = 0, loans = 0;
            var rosterBefore = new int[n];
            var loanBefore = new long[n];
            int crisisSegs = 0, chipIns = 0; long chipAmt = 0;
            long benchN = 0, benchZero = 0, benchLow = 0; double benchMood = 0;
            if (car != null) { car.FiredThisYear = false; car.FiredAtFinals = false; }
            for (int seg = 0; seg < segs; seg++)
            {
                w.BeginSegment();
                SegmentPlan plan = null;
                Club me = car?.Me;
                Dictionary<long, long> earn = null; bool crisisBefore = false;
                if (me != null)
                {
                    if (me.Runner.MediaInvitations.Count > 0) acc[me.Id].FatSegs++;
                    plan = car.Bot.SafePlan(w, me, seg);
                    earn = new Dictionary<long, long>();
                    foreach (var p in me.Team.Roster) earn[p.Id] = p.PersonalBusinessEarnings;
                    crisisBefore = me.InCrisis;
                }
                for (int i = 0; i < n; i++) { rosterBefore[i] = w.Clubs[i].Team.Roster.Count; loanBefore[i] = w.Clubs[i].LoanTaken; }
                var meRoster = me != null ? new List<Player>(me.Team.Roster) : null;
                w.ResolveSegment(plan);
                for (int i = 0; i < n; i++) SegmentStats(w, w.Clubs[i], acc[i]);
                rec.AfterSegment();
                if (me != null)
                {
                    // business accepted this segment raised the players' own earnings before any chip-in of this step
                    var sum = me.Runner.GetState().LastSummary;
                    if (sum != null) foreach (var o in sum.OffersAccepted) if (earn.ContainsKey(o.PlayerId)) earn[o.PlayerId] += Math.Max(0, o.Amount - o.ClubAmount);
                }

                EventResult ev = null;
                while (sf.Phase == EsportsManager.Session.EventPhase.Prepare || sf.Phase == EsportsManager.Session.EventPhase.PlayoffPrep)
                {
                    if (me != null) car.Bot.PrepareStage(w, me);
                    var e = sf.PlayNextStage();
                    if (!e.IsNone) throw new InvalidOperationException("Event stage refused: " + e.Code);
                }
                if (sf.Phase == EsportsManager.Session.EventPhase.Done) ev = sf.Current.Event;
                for (int i = 0; i < n; i++)
                {
                    var c = w.Clubs[i];
                    acc[i].Trace.Add(c.Team.Funds);
                    int lost = rosterBefore[i] - c.Team.Roster.Count;
                    if (lost > 0) { acc[i].Fire += lost; fireSales += lost; }
                    if (c.LoanTaken > loanBefore[i]) loans++;
                }
                if (me != null)
                {
                    var run = car.Run;
                    foreach (var p in me.Team.Roster)
                    {
                        if (me.Team.LaneOf(p) != null) continue;
                        benchN++; benchMood += p.Mood;
                        if (p.Mood <= 0f) benchZero++;
                        if (p.Mood <= 10f) benchLow++;
                    }
                    // chip-ins: what each player gave = his earnings before + this segment's business share - his earnings now
                    foreach (var p in meRoster)
                    {
                        long gave = earn[p.Id] - p.PersonalBusinessEarnings;
                        if (gave > 0) { chipIns++; chipAmt += gave; run.ChipIns++; run.ChipInAmount += gave; }
                    }
                    int lost = rosterBefore[me.Id] - me.Team.Roster.Count;
                    if (lost > 0) run.FireSales += lost;
                    bool fired = w.DismissalPending && me.Bankrupt && !me.IsPlayer;
                    if (!crisisBefore && (me.InCrisis || fired)) run.CrisisStarts++;
                    if (me.InCrisis) { crisisSegs++; run.CrisisSegments++; }
                    if (crisisBefore && !me.InCrisis && !fired) run.CrisisResolved++;
                    if (fired)
                    {
                        run.Firings.Add(new Firing { Year = year, Seg = seg, From = me.Id, To = -1 });
                        car.FiredThisYear = true;
                        if (ev != null && ev.Type == EventType.Finals) car.FiredAtFinals = true;
                    }
                    w.Notices.Clear(); // the UI acknowledges them; counted above
                }
                if (ev != null)
                {
                    if (samples != null) rec.Samples(ev, samples.Samples);
                    if (ev.Type == EventType.Finals)
                    {
                        output.League = BuildLeagueYear(w, ev, acc, me, fireSales, loans);
                        if (samples != null) samples.Champs.Add((year, ev.FinalOrder[0], w.Clubs[ev.FinalOrder[0]].Style));
                        rec.YearEndLabels(output.League, year);
                        if (me != null)
                        {
                            output.Player = BuildPlayerYear(w, me, ev, acc, rec);
                            output.Player.CrisisSegs = crisisSegs; output.Player.ChipIns = chipIns; output.Player.ChipInAmount = chipAmt;
                            output.Player.Fired = car.FiredThisYear; output.Player.ManagedWindow = !car.FiredAtFinals;
                            output.Player.BenchN = benchN; output.Player.BenchZero = benchZero; output.Player.BenchLow = benchLow; output.Player.BenchMood = benchMood;
                        }
                    }
                    sf.Acknowledge(); // after the finals: style evaluation and the transfer window open (EndYear)
                }
                // fired mid-season: take the best dismissal offer now; the season goes on (fired at the finals: after the window)
                if (car != null && w.DismissalPending && !car.FiredAtFinals) TakeDismissalOffer(w, car);
            }
            if (w.Window != null)
            {
                if (car == null || car.FiredAtFinals) w.Window.HandOverToAi();
                else car.Bot.DriveWindow(w, car.Me);
            }
            var win = w.LastWindow;
            if (win == null || win.Year != year) throw new InvalidOperationException("The year " + year + " window did not close.");
            var log = rec.WindowLog(win, car != null && !car.FiredAtFinals ? car.Me : null);
            output.League.Window = log;
            foreach (var cs in output.League.Clubs) cs.StyleAfter = w.Clubs[cs.Id].Style;
            if (output.Player != null)
            {
                var p = output.Player;
                p.Xlog = log;
                if (p.ManagedWindow)
                {
                    var me = car.Me;
                    foreach (var o in win.Offers)
                    {
                        if (o.SellerId == me.Id) { p.PoachRecv++; if (o.Accepted == true) p.PoachLost++; else if (o.Accepted == false) p.PoachRetained++; }
                        if (o.BuyerId == me.Id) p.PoachMade++;
                    }
                    foreach (var l in win.Lots) if (l.Sold && l.TopBidder == me.Id) p.Bought++;
                    foreach (var u in win.UnsoldSales) if (u.ClubId == me.Id) p.UnsoldSold++;
                    p.Choice = Recorder.HubTag(win, me.Id);
                }
            }
            if (car != null && w.DismissalPending) TakeDismissalOffer(w, car);
            return output;
        }

        // The bot takes the first dismissal offer (strength ranks 5-8, strongest first; weak-offer top-up) and carries on there.
        private static void TakeDismissalOffer(LeagueWorld w, Career car)
        {
            if (w.Offers.Count == 0) throw new InvalidOperationException("A dismissal left no job offer.");
            var offer = w.Offers[0];
            var c = w.TakeOver(offer, w.Clubs[offer.ClubId].Name);
            var f = car.Run.Firings[car.Run.Firings.Count - 1];
            f.To = c.Id;
            car.Run.Firings[car.Run.Firings.Count - 1] = f;
            car.Me = c;
            car.Bot.OnNewClub();
        }

        private static void SegmentStats(LeagueWorld w, Club c, ClubAcc a)
        {
            var t = c.Team;
            a.Chem += t.Chemistry();
            a.Mood += t.AverageStarterMood();
            a.Stress += t.AverageStarterStress();
            a.Segs++;
            foreach (var p in t.Starters()) { a.Sat += w.Economy.Satisfaction(p); a.SatN++; }
            var sum = c.Runner.GetState().LastSummary;
            if (sum == null) return;
            a.Sp += sum.SponsorshipIncome; a.Live += sum.LivestreamIncome; a.Biz += sum.BusinessIncome;
            a.EvIn += sum.EventIncome; a.EvOut += sum.EventExpenses;
            a.MediaAcc += sum.MediaAccepted; a.MediaDec += sum.MediaDeclined; a.MediaOff += sum.MediaAccepted + sum.MediaDeclined; a.MediaInc += sum.MediaIncome;
            foreach (var ps in sum.Players)
            {
                a.Rest += ps.RestPoints;
                foreach (var tr in ps.Training)
                {
                    a.Tp++;
                    switch (tr.Target)
                    {
                        case TrainingTarget.Early: a.TE++; break;
                        case TrainingTarget.Mid: a.TM++; break;
                        case TrainingTarget.Late: a.TL++; break;
                        default: a.TC++; break;
                    }
                }
            }
            foreach (var s in sum.SponsorAttempts) { a.SpAtt++; if (s.Success) a.SpSucc++; }
        }

        private static double MeanS(float[] s) => s == null ? 0.0 : (s[0] + s[1] + s[2]) / 3.0;

        private static double MeanStarterRating(Club c)
        {
            var st = c.Team.Starters();
            if (st.Count == 0) return 0.0;
            double s = 0;
            foreach (var p in st) s += p.GetLaneScore(p.MainLane);
            return s / st.Count;
        }

        private static LeagueYear BuildLeagueYear(LeagueWorld w, EventResult finals, ClubAcc[] acc, Club me, int fireSales, int loans)
        {
            int year = w.Year;
            var ly = new LeagueYear
            {
                Year = year, Champ = finals.FinalOrder[0], ChampStyle = w.Clubs[finals.FinalOrder[0]].Style, WI = w.WageIndex,
                LeaguePop = w.LeaguePopularity(), FireSales = fireSales, Loans = loans,
            };
            foreach (var c in w.Clubs)
            {
                var a = acc[c.Id];
                int nspec = 0;
                foreach (var p in c.Team.Roster) if (p.Specialties.Count > 0) nspec++;
                ly.Clubs.Add(new ClubYearStats
                {
                    Id = c.Id, IsPlayer = me != null && c.Id == me.Id, StyleAtFinals = c.Style, StyleAfter = c.Style,
                    Label = w.StyleLabel(c), StarLead = w.StarLaneLead(c, out _),
                    Power = MeanS(w.PhaseStrength(c)), Raw = MeanStarterRating(c),
                    Chem = a.Chem / Math.Max(1, a.Segs), Mood = a.Mood / Math.Max(1, a.Segs), Stress = a.Stress / Math.Max(1, a.Segs),
                    Debt = c.Debt, Loan = c.LoanTaken - a.LoanStart, Fin = w.YearRank(year, c.Id), NSpecPlayers = nspec,
                    Roster = c.Team.Roster.Count, Funds = c.Team.Funds, Income = c.Ledger.Income, Wages = c.Ledger.Wages,
                    Prizes = c.Ledger.Prizes, Sp = a.Sp, Live = a.Live, Biz = a.Biz, EvIn = a.EvIn, EvOut = a.EvOut,
                    Floor = w.Ai.Floor(c), Tp = a.Tp, Segs = a.Segs,
                    MediaOffered = a.MediaOff, MediaAccepted = a.MediaAcc, MediaDeclined = a.MediaDec, MediaIncome = a.MediaInc, Defending = a.Defending,
                });
            }
            return ly;
        }

        private static PlayerYear BuildPlayerYear(LeagueWorld w, Club me, EventResult finals, ClubAcc[] acc, Recorder rec)
        {
            int year = w.Year;
            var a = acc[me.Id];
            var py = new PlayerYear
            {
                Year = year, Fin = w.YearRank(year, me.Id), Champ = finals.FinalOrder[0],
                FundsStart = a.FundsStart, Funds = me.Team.Funds, Trace = new List<long>(a.Trace),
                Sp = a.Sp, Live = a.Live, Biz = a.Biz, Prize = me.Ledger.Prizes, EvIn = a.EvIn, EvOut = a.EvOut,
                Income = me.Ledger.Income, Wages = me.Ledger.Wages, WbStart = a.WbStart, WbEnd = TransferWindow.WageBill(me), Fire = a.Fire,
                Chem = a.Chem / Math.Max(1, a.Segs), Mood = a.Mood / Math.Max(1, a.Segs), Stress = a.Stress / Math.Max(1, a.Segs),
                Sat = a.Sat / Math.Max(1, a.SatN), Tp = a.Tp, TE = a.TE, TM = a.TM, TL = a.TL, TC = a.TC, Rest = a.Rest,
                SpAtt = a.SpAtt, SpSucc = a.SpSucc, Roster = me.Team.Roster.Count, FatSegs = a.FatSegs,
                ClubId = me.Id, Defending = a.Defending, MediaOffered = a.MediaOff, MediaAccepted = a.MediaAcc, MediaDeclined = a.MediaDec, MediaIncome = a.MediaInc,
            };
            for (int k = 0; k < 3 && k < me.YearPlacings.Count; k++) py.Places[k] = me.YearPlacings[k];
            double aiChem = 0, aiMood = 0, aiRaw = 0; int no = 0;
            foreach (var c in w.Clubs)
            {
                if (c.Id == me.Id) continue;
                var o = acc[c.Id];
                aiChem += o.Chem / Math.Max(1, o.Segs); aiMood += o.Mood / Math.Max(1, o.Segs); aiRaw += MeanStarterRating(c); no++;
            }
            py.AiChem = aiChem / no; py.AiMood = aiMood / no; py.AiRaw = aiRaw / no;
            var s = w.PhaseStrength(me);
            if (s != null) { py.S = new double[] { s[0], s[1], s[2] }; py.Power = MeanS(s); }
            py.Raw = MeanStarterRating(me);
            var starters = new HashSet<long>(me.Team.Starters().Select(p => p.Id));
            double g = 0, gs = 0; int ng = 0, ngs = 0;
            foreach (var p in me.Team.Roster)
            {
                if (rec.YearStartPhaseMean(p, out double m0))
                {
                    double d = PhaseMean(w, p) - m0;
                    g += d; ng++;
                    if (starters.Contains(p.Id)) { gs += d; ngs++; }
                }
                py.NSpec += p.Specialties.Count;
                if (starters.Contains(p.Id)) py.NSpecSt += p.Specialties.Count;
                py.NSpecTrain += rec.TrainedSpecialties(p);
            }
            py.PhGain = ng > 0 ? g / ng : 0.0;
            py.StGain = ngs > 0 ? gs / ngs : 0.0;
            long mine = me.Ledger.Income - me.Ledger.Prizes;
            py.RankNp = 1;
            foreach (var c in w.Clubs) if (c.Id != me.Id && c.Ledger.Income - c.Ledger.Prizes > mine) py.RankNp++;
            return py;
        }

        /// <summary>Mean of the three raw main-lane phase ratings.</summary>
        public static double PhaseMean(LeagueWorld w, Player p) => (w.Ai.PhaseRating(p, 0) + w.Ai.PhaseRating(p, 1) + w.Ai.PhaseRating(p, 2)) / 3.0;
    }

    // --------------------------------------------------------------------------------------------------- recorder

    /// <summary>
    /// Per-world tracking that is not part of the game state: the specialties each player had when first seen (growth.md GV3
    /// "from training"), year-start snapshots (season growth, salary decomposition), bench streaks and the extra measurements.
    /// Reads only; never changes the world.
    /// </summary>
    public sealed class Recorder
    {
        private readonly LeagueWorld _w;
        private readonly SeedExtras _x;
        private readonly bool _league;
        private readonly Dictionary<long, HashSet<string>> _firstSpecs = new Dictionary<long, HashSet<string>>();
        private readonly Dictionary<long, double> _phaseMean0 = new Dictionary<long, double>();
        private readonly Dictionary<long, (int Club, double Base, double Bonus, double Wi, long Salary)> _salary0 = new Dictionary<long, (int, double, double, double, long)>();
        private readonly Dictionary<long, int> _benchStreak = new Dictionary<long, int>();
        private readonly Dictionary<(int Club, long Player), (int Year, double Value)> _joined = new Dictionary<(int, long), (int, double)>();

        /// <summary>Creates the recorder; <paramref name="extras"/> null = no extra measurements; <paramref name="league"/> = all-AI league.</summary>
        public Recorder(LeagueWorld w, SeedExtras extras, bool league)
        {
            _w = w; _x = extras; _league = league;
            SeeAll();
        }

        private void SeeAll()
        {
            foreach (var c in _w.Clubs) foreach (var p in c.Team.Roster) See(p);
            foreach (var p in _w.FreeAgents) See(p);
        }

        private void See(Player p)
        {
            if (_firstSpecs.ContainsKey(p.Id)) return;
            _firstSpecs[p.Id] = new HashSet<string>(p.Specialties);
        }

        /// <summary>Specialties of <paramref name="p"/> he did not have when first seen (gained by training).</summary>
        public int TrainedSpecialties(Player p)
        {
            if (!_firstSpecs.TryGetValue(p.Id, out var s)) return 0;
            int n = 0;
            foreach (var id in p.Specialties) if (!s.Contains(id)) n++;
            return n;
        }

        /// <summary>Year start: phase means and salary components of every rostered player.</summary>
        public void YearStart()
        {
            SeeAll();
            _phaseMean0.Clear(); _salary0.Clear();
            var e = _w.Economy;
            double h = e.Config.honorFactor, s = e.Config.specialtyFactor, wi = e.WageIndex;
            foreach (var c in _w.Clubs)
                foreach (var p in c.Team.Roster)
                {
                    if (!_joined.ContainsKey((c.Id, p.Id))) _joined[(c.Id, p.Id)] = (_w.Year, e.Value(p));
                    _phaseMean0[p.Id] = SimRunner.PhaseMean(_w, p);
                    double bonus = 1.0 + h * e.Honor(p) / 100.0 + s * p.Specialties.Count;
                    double baseSal = e.MarketSalary(p, 0f) / (1.0 + s * p.Specialties.Count) / wi;
                    _salary0[p.Id] = (c.Id, baseSal, bonus, wi, p.Salary);
                }
        }

        /// <summary>The year-start phase mean of a player rostered then.</summary>
        public bool YearStartPhaseMean(Player p, out double m) => _phaseMean0.TryGetValue(p.Id, out m);

        /// <summary>After a segment: first sight of new players; bench / starter mood (all-AI league only).</summary>
        public void AfterSegment()
        {
            SeeAll();
            if (_x == null || !_league || _w.Year == 0) return;
            foreach (var c in _w.Clubs)
                foreach (var p in c.Team.Roster)
                {
                    bool starter = c.Team.LaneOf(p) != null;
                    int bin = p.Mood <= 0f ? 0 : Math.Min(10, 1 + (int)Math.Floor((p.Mood - 1e-6) / 10f));
                    if (starter)
                    {
                        _x.StarterHist[bin]++; _x.StarterSum += p.Mood; _x.StarterN++;
                        _benchStreak[p.Id] = 0;
                        continue;
                    }
                    _x.BenchHist[bin]++; _x.BenchSum += p.Mood; _x.BenchN++;
                    int st = (_benchStreak.TryGetValue(p.Id, out int v) ? v : 0) + 1;
                    _benchStreak[p.Id] = st;
                    int b = st <= 2 ? 0 : st <= 5 ? 1 : st <= 11 ? 2 : 3;
                    _x.StreakSum[b] += p.Mood; _x.StreakN[b]++;
                }
        }

        /// <summary>Year-end style labels (extra measurement: share of clubs labelled Star).</summary>
        public void YearEndLabels(LeagueYear ly, int year)
        {
            if (_x == null || !_league) return;
            foreach (var c in ly.Clubs)
            {
                bool star = c.Label == ClubStyle.Star;
                if (year == 0) { _x.LabelYearsY0++; if (star) _x.StarLabelsY0++; }
                else { _x.LabelYears++; if (star) _x.StarLabels++; _x.StarLeads.Add(c.StarLead); }
            }
        }

        /// <summary>Full-system cycle samples of every series of an event (sim5 record_sample).</summary>
        public void Samples(EventResult ev, List<CycleSample> into)
        {
            var cfg = _w.Match;
            var layout = _w.Tournament.Simulator.Layout;
            foreach (var list in new[] { ev.RegularSeries, ev.PlayoffSeries })
                foreach (var s in list)
                {
                    var a = s.Result.SideA.Evaluation; var b = s.Result.SideB.Evaluation;
                    double v = SimMath.EquilibriumValue(cfg, layout, a.Input, b.Input, out double swing);
                    into.Add(new CycleSample
                    {
                        AE = a.Strength[0], AM = a.Strength[1], AL = a.Strength[2], BE = b.Strength[0], BM = b.Strength[1], BL = b.Strength[2],
                        V = v, Swing = swing,
                    });
                }
        }

        /// <summary>The log of a closed window (counts, auction, scouting, league size, renegotiation samples).</summary>
        public WindowLog WindowLog(TransferWindow win, Club me)
        {
            SeeAll();
            int player = me != null ? me.Id : -1;
            var w = _w;
            var log = new WindowLog { Year = win.Year, R = win.LeagueRatio, WiBefore = win.WageIndexBefore, WiAfter = win.WageIndexAfter };
            foreach (var r in win.Renewals) { if (r.Years > 0) log.Renewed++; else if (r.Years == 0) log.Released++; }
            foreach (var o in win.Offers)
            {
                log.PoachOffers++;
                if (o.Accepted == true) { log.PoachAccepted++; if (o.BuyerId != player && o.SellerId != player) log.AiAiPoach++; }
                else if (o.Accepted == false) log.PoachRetained++;
            }
            foreach (var l in win.Lots)
            {
                log.Lots++;
                if (l.Forced) log.ForcedListings++;
                switch (l.Kind) { case LotKind.Youth: log.LotsYouth++; break; case LotKind.Free: log.LotsFree++; break; default: log.LotsListed++; break; }
                foreach (int b in l.Bidders) if (b != player) log.LotAiBidders++;
                if (!l.Sold) { log.Unsold++; continue; }
                log.Sold++;
                switch (l.Kind)
                {
                    case LotKind.Youth:
                        log.SoldYouth++; log.SoldPriceYouth += l.Price;
                        log.SoldYouthPotSum += l.Player.Potential; log.SoldYouthN++; log.SoldYouthPriceSum += l.Price;
                        break;
                    case LotKind.Free: log.SoldFree++; log.SoldPriceFree += l.Price; break;
                    default:
                        log.SoldListed++; log.SoldPriceListed += l.Price;
                        if (l.SellerId != player && l.TopBidder != player) log.AiAiListed++;
                        break;
                }
            }
            foreach (var l in win.Lots)
                if (l.Kind == LotKind.Listed) log.Sales.Add(Sale(win, l.SellerId, l.Sold ? l.TopBidder : -1, l.Sold ? "auction" : "unsold", l.Sold ? l.Price : 0, l.Player, l.Retiree));
            foreach (var m in win.MarketSales)
                log.Sales.Add(Sale(win, m.SellerId, m.BuyerId, m.BuyerId < 0 ? "league" : m.AfterAuction ? "free-after" : "free", m.Price, m.Player, false));
            foreach (var o in win.Offers)
                if (o.Accepted == true) log.Sales.Add(Sale(win, o.SellerId, o.BuyerId, "poach", o.Fee, o.Player, false));
            foreach (var sc in win.Scouted)
                log.Scouts.Add(new ScoutRec { Club = sc.ClubId, Age = sc.Player.Age, Salary = sc.Player.Salary, Market = w.Economy.MarketSalary(sc.Player), Potential = sc.Player.Potential, Rating = sc.Player.GetLaneScore(sc.Player.MainLane) });
            foreach (var sc in win.Scouted) { log.Scouted++; log.ScoutPotSum += sc.Player.Potential; if (sc.Player.Potential >= 85f) log.ScoutTalent++; }
            foreach (var c in w.Clubs)
                switch (HubTag(win, c.Id))
                {
                    case "auction": log.ChoiceAuction++; break;
                    case "scout": log.ChoiceScout++; break;
                    case "sell": log.ChoiceSell++; break;
                    default: log.ChoiceSkip++; break;
                }
            log.Retired = win.Retired.Count; log.Resigned = win.Resigned.Count;
            foreach (var u in win.UnsoldSales) { log.UnsoldSales++; log.UnsoldSalesValue += u.Price; if (u.ClubId == player) log.UnsoldSalesPlayer++; }
            log.UnsoldKept = win.UnsoldKept.Count;
            foreach (var c in w.Clubs)
                foreach (var p in c.Team.Roster)
                {
                    log.NSigned++;
                    if (p.Specialties.Count > 0) log.SpecSigned++;
                    if (TrainedSpecialties(p) > 0) log.SpecSignedTrain++;
                }
            log.NFree = w.FreeAgents.Count;
            log.NPlayers = log.NSigned + log.NFree;
            return log;
        }

        private SaleRec Sale(TransferWindow win, int seller, int buyer, string channel, long price, Player p, bool retiree)
        {
            var r = new SaleRec { Seller = seller, Buyer = buyer, Channel = channel, Price = price, Value = _w.Economy.Value(p), Age = p.Age, Retiree = retiree };
            if (_joined.TryGetValue((seller, p.Id), out var j)) { r.ValueJoin = j.Value; r.YearsAtClub = win.Year - j.Year + 1; }
            return r;
        }

        // rev 4 hub summary of one club: "auction" (bid on a lot), else "scout", else "sell" (listed or free-market sale), else "none".
        internal static string HubTag(TransferWindow win, int clubId)
        {
            foreach (var l in win.Lots) if (l.Bidders.Contains(clubId)) return "auction";
            foreach (var sc in win.Scouted) if (sc.ClubId == clubId) return "scout";
            foreach (var l in win.Lots) if (l.SellerId == clubId) return "sell";
            foreach (var m in win.MarketSales) if (m.SellerId == clubId && !m.AfterAuction) return "sell";
            return "none";
        }
    }

    // --------------------------------------------------------------------------------------------------- shared math

    /// <summary>Small helpers on top of the game's MatchFormulas (bots, samples, match-only checks).</summary>
    public static class SimMath
    {
        /// <summary>Tactics in the prototype's order (invade, teamfight, develop) - the tie-break order of every argmax.</summary>
        public static readonly MatchTactic[] Tactics = { MatchTactic.Invade, MatchTactic.Teamfight, MatchTactic.Develop };

        /// <summary>
        /// The maximin equilibrium value of the 3 x 3 noise-free p0 table (sim5 eq_value): (max_x min_y + min_y max_x) / 2, and the
        /// largest swing of A's three tactics against one B tactic.
        /// </summary>
        public static double EquilibriumValue(MatchConfig cfg, PhaseLayout layout, SideInput a, SideInput b, out double swing)
        {
            var ea = new SideEvaluation[3]; var eb = new SideEvaluation[3];
            for (int i = 0; i < 3; i++) { ea[i] = MatchFormulas.EvaluateSide(cfg, layout, a, Tactics[i]); eb[i] = MatchFormulas.EvaluateSide(cfg, layout, b, Tactics[i]); }
            var m = new double[3, 3];
            for (int x = 0; x < 3; x++) for (int y = 0; y < 3; y++) m[x, y] = MatchFormulas.EvaluateGame(cfg, ea[x], eb[y]).P0;
            double va = double.MinValue, vb = double.MaxValue; swing = 0;
            for (int x = 0; x < 3; x++) { double mn = double.MaxValue; for (int y = 0; y < 3; y++) mn = Math.Min(mn, m[x, y]); va = Math.Max(va, mn); }
            for (int y = 0; y < 3; y++)
            {
                double mx = double.MinValue, mn = double.MaxValue;
                for (int x = 0; x < 3; x++) { mx = Math.Max(mx, m[x, y]); mn = Math.Min(mn, m[x, y]); }
                vb = Math.Min(vb, mx); swing = Math.Max(swing, mx - mn);
            }
            return (va + vb) / 2.0;
        }

        /// <summary>P(win a best-of-<paramref name="bo"/>) with single-game p (sim5 series_prob).</summary>
        public static double SeriesProb(double p, int bo)
        {
            int need = bo / 2 + 1; double q = 1 - p, s = 0;
            for (int k = 0; k < need; k++) s += Binom(need - 1 + k, k) * Math.Pow(p, need) * Math.Pow(q, k);
            return s;
        }

        private static double Binom(int n, int k)
        {
            double r = 1;
            for (int i = 1; i <= k; i++) r = r * (n - k + i) / i;
            return r;
        }

        /// <summary>Median (mean of the two middle values for an even count).</summary>
        public static double Median(IEnumerable<double> v)
        {
            var s = v.OrderBy(x => x).ToList();
            if (s.Count == 0) return double.NaN;
            int n = s.Count;
            return n % 2 == 1 ? s[n / 2] : (s[n / 2 - 1] + s[n / 2]) / 2.0;
        }

        /// <summary>Linear-interpolation quantile (analyze5 q).</summary>
        public static double Q(IEnumerable<double> v, double p)
        {
            var s = v.OrderBy(x => x).ToList();
            if (s.Count == 0) return double.NaN;
            double k = (s.Count - 1) * p; int f = (int)Math.Floor(k), c = (int)Math.Ceiling(k);
            return s[f] + (s[c] - s[f]) * (k - f);
        }

        /// <summary>Mean (NaN for none).</summary>
        public static double Mean(IEnumerable<double> v)
        {
            double s = 0; int n = 0;
            foreach (var x in v) { s += x; n++; }
            return n == 0 ? double.NaN : s / n;
        }

        /// <summary>100 x share of true values (NaN for none).</summary>
        public static double Pct(IEnumerable<bool> v)
        {
            int t = 0, n = 0;
            foreach (var x in v) { if (x) t++; n++; }
            return n == 0 ? double.NaN : 100.0 * t / n;
        }
    }
}
