using System;
using System.Collections.Generic;
using EsportsManager.Players;

namespace EsportsManager.Leagues
{
    /// <summary>Steps of the transfer window in their order (transfer.md rev 4 Overview 1-7).</summary>
    public enum TransferStep
    {
        /// <summary>1 retirement requests (after the finals, before the rollover).</summary>
        Retirement = 0,
        /// <summary>2 yearly rollover (automatic).</summary>
        Rollover = 1,
        /// <summary>3 renewals of expired contracts.</summary>
        Renewal = 2,
        /// <summary>4 AI poach offers (two rounds in club id order).</summary>
        Poaching = 3,
        /// <summary>5 the transfer hub (free order for the player).</summary>
        Hub = 4,
        /// <summary>5a the auction (once per window; entered from the hub or at the finish).</summary>
        Auction = 5,
        /// <summary>6 finish: AI scouting and re-signing.</summary>
        Finish = 6,
        /// <summary>7 the window is over (new year).</summary>
        Done = 7,
    }

    /// <summary>What the window waits for from the player (None = it can run on).</summary>
    public enum TransferWait
    {
        /// <summary>Nothing.</summary>
        None = 0,
        /// <summary>Answer every retirement request (agree / retain / sell).</summary>
        Retirement,
        /// <summary>Renew (1-3 years) or release every expired player.</summary>
        Renewal,
        /// <summary>Accept or retain an incoming offer.</summary>
        PoachResponse,
        /// <summary>The transfer hub: list, sell, poach, sign, scout, enter the auction, or finish.</summary>
        Hub,
        /// <summary>Raise / exit / auto-bid on the running lot.</summary>
        AuctionBid,
        /// <summary>The auction is over: the player confirms its summary (<see cref="TransferWindow.ConfirmAuction"/>).</summary>
        AuctionReview,
    }

    /// <summary>Answers to a retirement request (talent.md rev 4).</summary>
    public enum RetireAnswer
    {
        /// <summary>He retires at the rollover.</summary>
        Agree = 0,
        /// <summary>He stays (挽留): mood drop, stress gain x retain_stress_mult.</summary>
        Retain = 1,
        /// <summary>He is listed for the auction when the hub opens.</summary>
        Sell = 2,
    }

    /// <summary>Why a player action was refused.</summary>
    public enum TransferError
    {
        /// <summary>Done.</summary>
        None = 0,
        /// <summary>The window does not wait for this action now.</summary>
        WrongStep,
        /// <summary>Unknown player / request / lot.</summary>
        Unknown,
        /// <summary>Contract years outside 1..3.</summary>
        BadYears,
        /// <summary>Not every request / renewal has been answered.</summary>
        Unanswered,
        /// <summary>Not enough funds.</summary>
        Funds,
        /// <summary>Roster would exceed 8 (listed players count as gone).</summary>
        RosterFull,
        /// <summary>(AI guards) the roster would end below 5, or a lane would lose its only main-lane starter.</summary>
        RosterGuard,
        /// <summary>Finish refused: fewer than 5 players or a lane without an adult main-lane player (listed players count as gone).</summary>
        IncompleteRoster,
        /// <summary>Not allowed for this player (signed this year, already offered, retained before, locked lot, lane scouted ...).</summary>
        NotAllowed,
        /// <summary>The auction already ran this window.</summary>
        AuctionDone,
        /// <summary>Free market: no AI club buys him (the player may withdraw or sell to the league).</summary>
        NoBuyer,
    }

    /// <summary>A retirement request (talent.md rev 4 退役请求).</summary>
    public sealed class RetirementCase
    {
        /// <summary>Club and player.</summary>
        public int ClubId; public Player Player;
        /// <summary>True at the mandatory age: notice only, he retires.</summary>
        public bool Forced;
        /// <summary>Value (with the age discount) when asked, for the sell option.</summary>
        public long Value;
        /// <summary>null = open; the answer (forced cases are <see cref="RetireAnswer.Agree"/>).</summary>
        public RetireAnswer? Answer;
    }

    /// <summary>An expired contract (step 3).</summary>
    public sealed class RenewalCase
    {
        /// <summary>Club and player.</summary>
        public int ClubId; public Player Player;
        /// <summary>Salary before the renewal.</summary>
        public long OldSalary;
        /// <summary>The salary asked for 1 / 2 / 3 years (index 0..2) and their breakdowns (same R for every length).</summary>
        public long[] Ask = new long[3];
        /// <summary>Breakdowns of <see cref="Ask"/>.</summary>
        public SalaryBreakdown[] Breakdown = new SalaryBreakdown[3];
        /// <summary>null = open, 0 = released, 1..3 = renewed years.</summary>
        public int? Years;
    }

    /// <summary>A poach offer (step 4, or the player's poach in the hub with round 0).</summary>
    public sealed class PoachOffer
    {
        /// <summary>Round (1-based; 0 = the player's hub offer), buyer, seller and the player.</summary>
        public int Round, BuyerId, SellerId; public Player Player;
        /// <summary>Fee = value x U(1.0, 1.3).</summary>
        public long Fee;
        /// <summary>His salary at the buyer (signing salary, 2 years) and the retain salary: max(current salary, buyer salary x 1.1).</summary>
        public long NewSalary, RetainSalary;
        /// <summary>Value and salary satisfaction at the time of the offer (pop-up).</summary>
        public long Value; public float Satisfaction;
        /// <summary>False when he was retained before in this contract (only accepting is possible).</summary>
        public bool CanRetain;
        /// <summary>null = open, true accepted (he moved), false retained.</summary>
        public bool? Accepted;
    }

    /// <summary>Kinds of auction lots.</summary>
    public enum LotKind
    {
        /// <summary>A club's listed player.</summary>
        Listed = 0,
        /// <summary>One of this year's youth players (league lot).</summary>
        Youth = 1,
        /// <summary>A mature free agent (league lot).</summary>
        Free = 2,
    }

    /// <summary>One auction lot and its bidding state (step 5a).</summary>
    public sealed class AuctionLot
    {
        /// <summary>The player.</summary>
        public Player Player;
        /// <summary>Kind and seller (-1 = the league).</summary>
        public LotKind Kind; public int SellerId = -1;
        /// <summary>True when the listing was forced (debt over the line).</summary>
        public bool Forced;
        /// <summary>True for a retiree his club chose to sell.</summary>
        public bool Retiree;
        /// <summary>Start price (F2, or the player's reserve for his listings) and the current price (rounded to 100).</summary>
        public long StartPrice, Price;
        /// <summary>Top bidder club id, -1 none.</summary>
        public int TopBidder = -1;
        /// <summary>Clubs still in, in bidding order (popularity, then id).</summary>
        public List<int> InClubs = new List<int>();
        /// <summary>Clubs that bid at least once.</summary>
        public HashSet<int> Bidders = new HashSet<int>();
        /// <summary>True once finished; <see cref="TopBidder"/> &gt;= 0 = sold.</summary>
        public bool Finished;
        /// <summary>Index into <see cref="InClubs"/> of the next club to ask in the running round, and whether anyone raised this round.</summary>
        internal int Cursor; internal bool RaisedThisRound, Opened;
        /// <summary>AI limits (F4) per club id.</summary>
        internal Dictionary<int, double> Limits = new Dictionary<int, double>();
        /// <summary>True when sold.</summary>
        public bool Sold => Finished && TopBidder >= 0;
    }

    /// <summary>A completed sale outside the auction bidding (free market F5 or the league at the fire-sale price).</summary>
    public sealed class MarketSale
    {
        /// <summary>Seller, buyer (-1 = the league) and the player.</summary>
        public int SellerId, BuyerId = -1; public Player Player;
        /// <summary>Price paid.</summary>
        public long Price;
        /// <summary>True when it followed an unsold auction listing.</summary>
        public bool AfterAuction;
    }

    /// <summary>
    /// The transfer window (design/gdd/transfer.md rev 4; economy.md rev 4 F3/F4/F6/F7; talent.md rev 4; league.md rev 4 AI 转会期).
    /// Retirement requests, the rollover, renewals and the AI poach rounds run in order; then the transfer hub, where the player
    /// acts in any order (list with a reserve, sell on the free market, poach, sign free agents, scout each lane once, enter the
    /// auction once) and only "完成转会" checks the roster. Every club follows the same rules; the AI decides by the documented
    /// rules and the player club (unless <c>playerClubId</c> is -1 = autopilot / warm-up) answers through the public methods.
    /// <see cref="Continue"/> runs until the next player decision (<see cref="Waiting"/>) or the end. Shared-pool operations run
    /// in club id order; every random draw is keyed (league.md 随机数), so a player's choice never changes an AI draw.
    /// </summary>
    public sealed class TransferWindow
    {
        private readonly LeagueWorld _w;
        private readonly int _player;
        private readonly HashSet<long> _youth = new HashSet<long>();
        private readonly HashSet<long> _noBuyer = new HashSet<long>();
        private int _poachRound = 1, _poachIndex;
        private int _lotIndex;
        private PoachOffer _incoming;
        private bool _retirementsOpened, _hubOpened, _auctionStarted, _auctionDone, _playerSeated, _auctionReviewed, _finishRequested;

        /// <summary>Listed players nobody bought that were sold to the league at the end of the auction (club id, player, price).</summary>
        public List<(int ClubId, Player Player, long Price)> UnsoldSales { get; } = new List<(int, Player, long)>();
        /// <summary>Listed AI players nobody bought that stayed because of the roster / last-in-lane guard (club id, player).</summary>
        public List<(int ClubId, Player Player)> UnsoldKept { get; } = new List<(int, Player)>();
        /// <summary>Free-market sales (F5) and sales to the league, in order.</summary>
        public List<MarketSale> MarketSales { get; } = new List<MarketSale>();

        /// <summary>The window's year (the year that just ended; keys use it).</summary>
        public int Year { get; }
        /// <summary>Current step.</summary>
        public TransferStep Step { get; private set; } = TransferStep.Retirement;
        /// <summary>What the player has to do now.</summary>
        public TransferWait Waiting { get; private set; }
        /// <summary>The player club id (-1 = autopilot / all AI).</summary>
        public int PlayerClubId => _player;
        /// <summary>Wage index before and after this window's update.</summary>
        public double WageIndexBefore, WageIndexAfter;
        /// <summary>League income / (wages + event expenses) of the ended year (F3 R).</summary>
        public double LeagueRatio;
        /// <summary>Retirement requests of every club.</summary>
        public List<RetirementCase> Retirements { get; } = new List<RetirementCase>();
        /// <summary>Players who retired this window.</summary>
        public List<Player> Retired { get; } = new List<Player>();
        /// <summary>Generated youth and free agents.</summary>
        public List<Player> NewPlayers { get; } = new List<Player>();
        /// <summary>Expired contracts of every club.</summary>
        public List<RenewalCase> Renewals { get; } = new List<RenewalCase>();
        /// <summary>Every poach offer made (AI rounds and the player's hub offers).</summary>
        public List<PoachOffer> Offers { get; } = new List<PoachOffer>();
        /// <summary>Scouted players (club id, lane, player) in order.</summary>
        public List<(int ClubId, string Lane, Player Player)> Scouted { get; } = new List<(int, string, Player)>();
        /// <summary>Auction lots in auction order (built when the hub opens; the player may add / remove listings until the auction runs).</summary>
        public List<AuctionLot> Lots { get; } = new List<AuctionLot>();
        /// <summary>Free-agent signings (club id, player) in order (player hub signings and AI re-signs).</summary>
        public List<(int ClubId, Player Player)> Resigned { get; } = new List<(int, Player)>();

        private LeagueConfig Cfg => _w.Config;
        private TransferConfig X => _w.Config.transfer;
        private EconomyRules Eco => _w.Economy;

        /// <summary>Creates the window for <paramref name="year"/>; nothing runs until <see cref="Continue"/>.</summary>
        public TransferWindow(LeagueWorld world, int year, int playerClubId)
        {
            _w = world ?? throw new ArgumentNullException(nameof(world));
            Year = year;
            _player = playerClubId;
        }

        private bool _handedOver;
        private bool Active => _player >= 0 && !_handedOver;
        private bool IsPlayer(Club c) => Active && c.Id == _player;
        private Club Player => _player >= 0 ? _w.Clubs[_player] : null;

        /// <summary>True once the auction has run this window (no more listings; the hub's auction entry is closed).</summary>
        public bool AuctionDone => _auctionDone;
        /// <summary>True when the player club bids in the auction (it entered it from the hub).</summary>
        public bool PlayerSeated => _playerSeated;

        /// <summary>
        /// Hands the player club's remaining decisions to the AI rules (scripted auto-play, tests) and runs the window to the end.
        /// </summary>
        public void HandOverToAi()
        {
            if (Step == TransferStep.Done) return;
            var me = Player;
            bool inHub = Step == TransferStep.Hub;
            _handedOver = true;
            if (me != null)
            {
                foreach (var r in Retirements) if (r.ClubId == me.Id && r.Answer == null) ApplyRetireAnswer(r, AiRetireAnswer(me, r.Player));
                foreach (var r in Renewals) if (r.ClubId == me.Id && r.Years == null) DecideAiRenewal(me, r);
                if (PendingIncoming != null) Resolve(_incoming, AiPoachResponse(me, _incoming));
                if (inHub && !_auctionStarted) AiListings(me);
            }
            _finishRequested = true;
            _playerSeated = false;
            Waiting = TransferWait.None;
            Continue();
        }

        // ================================================================== driver

        /// <summary>
        /// Runs the window until the player has to decide (<see cref="Waiting"/> != None) or it is done (then the world rolls the
        /// year). Returns <see cref="TransferError.Unanswered"/> when the current wait is not satisfied yet.
        /// </summary>
        public TransferError Continue()
        {
            while (true)
            {
                switch (Step)
                {
                    case TransferStep.Retirement:
                        if (!_retirementsOpened) { _retirementsOpened = true; OpenRetirements(); }
                        if (Open(Retirements, r => r.Answer == null)) return Wait(TransferWait.Retirement);
                        Step = TransferStep.Rollover;
                        break;
                    case TransferStep.Rollover:
                        Rollover();
                        Step = TransferStep.Renewal;
                        OpenRenewals();
                        break;
                    case TransferStep.Renewal:
                        if (Open(Renewals, r => r.Years == null)) return Wait(TransferWait.Renewal);
                        FinishRenewals();
                        Step = TransferStep.Poaching;
                        break;
                    case TransferStep.Poaching:
                        if (_incoming != null && _incoming.Accepted == null) return Wait(TransferWait.PoachResponse);
                        if (!RunPoachRounds()) return Wait(TransferWait.PoachResponse);
                        Step = TransferStep.Hub;
                        break;
                    case TransferStep.Hub:
                        if (!_hubOpened) { _hubOpened = true; OpenHub(); }
                        if (Active && !_finishRequested) return Wait(TransferWait.Hub);
                        Waiting = TransferWait.None;
                        if (!_auctionStarted) { StartAuction(false); break; }
                        Step = TransferStep.Finish;
                        break;
                    case TransferStep.Auction:
                        if (!RunAuction()) return Wait(TransferWait.AuctionBid);
                        if (!_auctionDone) { _auctionDone = true; ResolveUnsold(); }
                        if (Active && !_auctionReviewed && PlayerInAuction) return Wait(TransferWait.AuctionReview);
                        Waiting = TransferWait.None;
                        Step = _finishRequested || !Active ? TransferStep.Finish : TransferStep.Hub;
                        break;
                    case TransferStep.Finish:
                        RunFinish();
                        Step = TransferStep.Done;
                        Waiting = TransferWait.None;
                        _w.CloseWindow();
                        return TransferError.None;
                    default:
                        return TransferError.None;
                }
            }
        }

        private TransferError Wait(TransferWait w) { Waiting = w; return TransferError.None; }

        /// <summary>True when the player club took part in the auction (it bid, or it had listings).</summary>
        public bool PlayerInAuction
        {
            get
            {
                if (_player < 0) return false;
                if (_playerSeated) return true;
                foreach (var l in Lots) if (l.SellerId == _player) return true;
                return false;
            }
        }

        /// <summary>The player confirms the auction summary; the window returns to the hub (or finishes).</summary>
        public TransferError ConfirmAuction()
        {
            if (Waiting != TransferWait.AuctionReview) return TransferError.WrongStep;
            _auctionReviewed = true;
            Waiting = TransferWait.None;
            return Continue();
        }

        private bool Open<T>(List<T> list, Func<T, bool> open) where T : class
        {
            foreach (var x in list) if (open(x)) return true;
            return false;
        }

        // ================================================================== 1. retirement requests (talent.md rev 4)

        private void OpenRetirements()
        {
            foreach (var c in _w.Clubs)
                foreach (var p in c.Team.Roster)
                {
                    long pid = p.Id;
                    var req = _w.Talent.RetireRequestOf(p, () => _w.Keys.U01("retire", Year, pid));
                    if (req == RetireRequest.None) continue;
                    var rc = new RetirementCase { ClubId = c.Id, Player = p, Forced = req == RetireRequest.Forced, Value = (long)Math.Round(Eco.Value(p)) };
                    Retirements.Add(rc);
                    if (rc.Forced) rc.Answer = RetireAnswer.Agree;
                    else if (!IsPlayer(c)) ApplyRetireAnswer(rc, AiRetireAnswer(c, p));
                }
        }

        /// <summary>
        /// AI answer (league.md AI 转会期): the lane's only adult main-lane player -> retain; else value (with the age discount)
        /// >= ai_sell_min and the roster keeps >= 5 after listing -> sell; else agree.
        /// </summary>
        public RetireAnswer AiRetireAnswer(Club c, Player p)
        {
            if (SoleAdultMain(c, p)) return RetireAnswer.Retain;
            if (Eco.Value(p) >= X.aiSellMin && c.Team.Roster.Count - 1 >= Cfg.ai.minRoster) return RetireAnswer.Sell;
            return RetireAnswer.Agree;
        }

        private void ApplyRetireAnswer(RetirementCase rc, RetireAnswer a)
        {
            rc.Answer = a;
            var p = rc.Player;
            if (a == RetireAnswer.Retain)
            {
                var t = Cfg.talent;
                p.Mood -= t.retainMoodDrop;
                p.RetainStressMult = t.retainStressMult;
            }
            else if (a == RetireAnswer.Sell) _w.Market(p).RetireSellYear = Year;
        }

        /// <summary>The player answers a retirement request of his club (forced ones are already answered).</summary>
        public TransferError AnswerRetirement(long playerId, RetireAnswer answer)
        {
            if (Step != TransferStep.Retirement) return TransferError.WrongStep;
            foreach (var r in Retirements)
                if (r.ClubId == _player && r.Player.Id == playerId && r.Answer == null) { ApplyRetireAnswer(r, answer); return TransferError.None; }
            return TransferError.Unknown;
        }

        // ================================================================== 2. rollover

        private void Rollover()
        {
            var t = Cfg.talent;
            var all = new List<Player>();
            foreach (var c in _w.Clubs) all.AddRange(c.Team.Roster);
            all.AddRange(_w.FreeAgents);
            foreach (var p in all) _w.Growth.AdvanceYear(p);
            var agreed = new HashSet<long>();
            foreach (var r in Retirements) if (r.Answer == RetireAnswer.Agree) agreed.Add(r.Player.Id);
            foreach (var c in _w.Clubs)
                foreach (var p in new List<Player>(c.Team.Roster))
                {
                    if (!agreed.Contains(p.Id) && !_w.Talent.MustRetire(p)) continue;
                    c.Team.RemovePlayer(p); Retired.Add(p);
                    _w.AddNews(new NewsItem { Kind = NewsKind.Retirement, ClubId = c.Id, PlayerName = p.Name });
                }
            foreach (var p in new List<Player>(_w.FreeAgents))
            {
                long pid = p.Id;
                if (_w.Talent.RetiresFree(p, () => _w.Keys.U01("ret", Year, pid))) { _w.FreeAgents.Remove(p); Retired.Add(p); }
            }
            float mu = _w.Talent.SupplyMean(_w.LeaguePopularity());
            var rng = _w.Keys.Stream("supply", Year);
            var lanes = _w.Players.lanes;
            for (int i = 0; i < t.youthCount; i++)
            {
                var p = _w.Talent.Generate(rng, lanes[rng.NextInt(0, lanes.Length)].id, t.youthAgeMin, t.youthAgeMax, mu);
                _youth.Add(p.Id); _w.Market(p).YouthYear = Year; _w.FreeAgents.Add(p); NewPlayers.Add(p);
            }
            for (int i = 0; i < t.freeCount; i++)
            {
                var p = _w.Talent.Generate(rng, lanes[rng.NextInt(0, lanes.Length)].id, t.freeAgeMin, t.freeAgeMax, mu);
                _w.FreeAgents.Add(p); NewPlayers.Add(p);
            }
            _w.Talent.ApplyPoolCap(_w.FreeAgents, p => _youth.Contains(p.Id));
            // F3 wage index from the ended year (income without transfers / fire sales / loans / capital)
            long inc = 0, exp = 0;
            foreach (var c in _w.Clubs) { inc += c.Ledger.Income; exp += c.Ledger.Wages + c.Ledger.EventExpenses; }
            LeagueRatio = inc / (double)Math.Max(1L, exp);
            WageIndexBefore = Eco.WageIndex;
            Eco.WageIndex = Eco.NextWageIndex(Eco.WageIndex, LeagueRatio);
            WageIndexAfter = Eco.WageIndex;
            _w.WageIndexHistory.Add(WageIndexAfter);
            // economy F6 rev 4: no renegotiation; "wants a transfer" = underpaid and unhappy, re-checked every window
            foreach (var c in _w.Clubs) foreach (var p in c.Team.Roster) _w.Market(p).WantsTransfer = Eco.WantsTransfer(p);
            foreach (var c in _w.Clubs) Lineup(c);
            _w.Invalidate();
        }

        // The AI picks its lineup by rule 1; the player club keeps its main-lane starters, gives a lane played off-lane back to an
        // adult main-lane player of the roster, then fills empty lanes (adults only).
        private void Lineup(Club c)
        {
            if (!IsPlayer(c)) { if (c.Team.Roster.Count > 0) _w.Ai.PickLineup(c); return; }
            var team = c.Team;
            foreach (var lane in _w.Players.lanes)
            {
                var cur = team.GetStarter(lane.id);
                if (cur != null && cur.MainLane == lane.id && team.CanStart(cur)) continue;
                Player owner = null;
                foreach (var p in team.Roster)
                    if (p.MainLane == lane.id && team.CanStart(p) && (owner == null || p.GetLaneScore(lane.id) > owner.GetLaneScore(lane.id))) owner = p;
                if (owner == null) continue;
                if (cur != null) team.ClearStarter(lane.id);
                string from = team.LaneOf(owner);
                if (from != null) team.ClearStarter(from);
                team.SetStarter(lane.id, owner);
            }
            foreach (var lane in _w.Players.lanes)
            {
                var cur = team.GetStarter(lane.id);
                if (cur != null && team.CanStart(cur)) continue;
                if (cur != null) team.ClearStarter(lane.id);
                Player best = null;
                foreach (var p in team.Roster)
                {
                    if (team.LaneOf(p) != null || !team.CanStart(p)) continue;
                    bool main = p.MainLane == lane.id, bmain = best != null && best.MainLane == lane.id;
                    if (best == null || (main && !bmain) || (main == bmain && p.GetLaneScore(lane.id) > best.GetLaneScore(lane.id))) best = p;
                }
                if (best != null) team.SetStarter(lane.id, best);
            }
        }

        // ================================================================== 3. renewals

        /// <summary>AI renewal length: age &lt;= 23 -> 3 years, &lt;= 27 -> 2, else 1.</summary>
        public int AiRenewYears(int age) => age <= X.renewYoungMaxAge ? 3 : age <= X.renewMidMaxAge ? 2 : 1;

        private void OpenRenewals()
        {
            foreach (var c in _w.Clubs)
            {
                var list = new List<Player>();
                foreach (var p in c.Team.Roster) if (p.ContractYearsLeft <= 0) list.Add(p);
                list.Sort((a, b) =>
                {
                    int sa = c.Team.LaneOf(a) != null ? 0 : 1, sb = c.Team.LaneOf(b) != null ? 0 : 1;
                    if (sa != sb) return sa.CompareTo(sb);
                    int k = b.GetLaneScore(b.MainLane).CompareTo(a.GetLaneScore(a.MainLane));
                    return k != 0 ? k : a.Id.CompareTo(b.Id);
                });
                foreach (var p in list)
                {
                    float r = Eco.DrawSalaryRandom(_w.SalaryStream(p, LeagueWorld.SalaryKind.Renew));
                    var rc = new RenewalCase { ClubId = c.Id, Player = p, OldSalary = p.Salary };
                    for (int y = 1; y <= 3; y++) { rc.Breakdown[y - 1] = Eco.Breakdown(p, y, r, true); rc.Ask[y - 1] = rc.Breakdown[y - 1].Total; }
                    Renewals.Add(rc);
                    if (!IsPlayer(c)) DecideAiRenewal(c, rc);
                }
            }
        }

        /// <summary>
        /// AI renewal rule (transfer.md 3): starters and a lane's only main-lane player renew at funds >= 0 (older than 28 and not
        /// the lane's only main-lane player: also the bench test); bench players need value / (salary / WI) >= 1.5 + offset and
        /// funds >= floor with the new wage bill. Applies the decision.
        /// </summary>
        internal void DecideAiRenewal(Club c, RenewalCase rc)
        {
            var p = rc.Player;
            int years = AiRenewYears(p.Age);
            long ask = rc.Ask[years - 1];
            bool sole = SoleMain(c, p);
            bool benchTest = Eco.Value(p) / (ask / Eco.WageIndex) >= X.benchRenew + c.Personality.OffRenew;
            bool ok;
            if (c.Team.LaneOf(p) != null || sole)
            {
                ok = c.Team.Funds >= 0;
                if (ok && p.Age > X.renewAgeTestAbove && !sole) ok = benchTest;
            }
            else
            {
                long bill = WageBill(c) - p.Salary + ask;
                ok = benchTest && c.Team.Funds >= FloorWith(c, bill);
            }
            ApplyRenewal(c, rc, ok ? years : 0);
        }

        private void ApplyRenewal(Club c, RenewalCase rc, int years)
        {
            rc.Years = years;
            var p = rc.Player;
            if (years > 0)
            {
                p.Salary = (int)rc.Ask[years - 1];
                p.ContractYearsLeft = years;
                var m = _w.Market(p);
                m.Retained = false;
            }
            else _w.Release(c, p);
        }

        /// <summary>The player renews an expired contract for 1-3 years at the asked salary (funds may go negative).</summary>
        public TransferError Renew(long playerId, int years)
        {
            if (Step != TransferStep.Renewal) return TransferError.WrongStep;
            if (years < 1 || years > 3) return TransferError.BadYears;
            var rc = PlayerRenewal(playerId);
            if (rc == null) return TransferError.Unknown;
            ApplyRenewal(_w.Clubs[_player], rc, years);
            return TransferError.None;
        }

        /// <summary>The player lets an expired player go (to the free pool, no fee).</summary>
        public TransferError Release(long playerId)
        {
            if (Step != TransferStep.Renewal) return TransferError.WrongStep;
            var rc = PlayerRenewal(playerId);
            if (rc == null) return TransferError.Unknown;
            ApplyRenewal(_w.Clubs[_player], rc, 0);
            return TransferError.None;
        }

        private RenewalCase PlayerRenewal(long id)
        {
            foreach (var r in Renewals) if (r.ClubId == _player && r.Player.Id == id && r.Years == null) return r;
            return null;
        }

        private void FinishRenewals()
        {
            foreach (var c in _w.Clubs)
            {
                if (IsPlayer(c)) { Lineup(c); continue; }
                // keep the AI invariants for the poach step (sim: resign_fill when below 5)
                if (c.Team.Roster.Count < Cfg.ai.minRoster) AiResign(c);
                _w.Ai.PickLineup(c);
            }
            _w.Invalidate();
        }

        // ================================================================== 4. AI poach offers

        /// <summary>Fee of a poach: value x U(fee_min, fee_max), keyed ("fee", year, buyer, player).</summary>
        public long PoachFee(Club buyer, Player p)
            => (long)Math.Round(Eco.Value(p) * (X.feeMin + (X.feeMax - X.feeMin) * _w.Keys.U01("fee", Year, buyer.Id, p.Id)));

        /// <summary>True when <paramref name="p"/> of <paramref name="seller"/> may be a poach target at all (transfer.md guards).</summary>
        public bool CanBeTarget(Club seller, Player p)
        {
            if (seller.Team.Roster.Count <= Cfg.ai.minRoster) return false;
            string lane = seller.Team.LaneOf(p);
            if (lane == null || lane != p.MainLane) return false;
            if (SoleMain(seller, p)) return false;
            if (IsListed(p)) return false;
            return _w.Market(p).OfferedYear != Year;
        }

        /// <summary>F1 poach score: R_main x 1.5 (buyer's weakest lane) x 2 (wants a transfer) x (1 + honor/100).</summary>
        public double PoachScore(Club buyer, Player p, string weakestLane)
        {
            var m = _w.Market(p);
            return p.GetLaneScore(p.MainLane) * (p.MainLane == weakestLane ? X.poachWeakLaneBonus : 1f)
                * (m.WantsTransfer ? X.poachWantsBonus : 1f) * (1.0 + m.Honor / 100.0);
        }

        /// <summary>
        /// AI target (transfer.md 4): roster &lt; 8; fee &lt;= funds - floor; the best-scoring eligible starter of the reigning finals
        /// champion if one is affordable, else of the whole league. Null = no offer.
        /// </summary>
        public Player AiPoachTarget(Club c, out Club seller, out long fee)
        {
            seller = null; fee = 0;
            if (c.Team.Roster.Count >= Cfg.ai.maxRoster) return null;
            double cap = c.Team.Funds - _w.Ai.Floor(c);
            string wl = _w.WeakestLane(c);
            Player best = null, bestCh = null; double bs = 0, bc = 0; Club bo = null, bco = null; long bf = 0, bcf = 0;
            foreach (var o in _w.Clubs)
            {
                if (o == c) continue;
                bool champ = o.LastYearFinalsPlace == 1;
                foreach (var p in o.Team.Starters())
                {
                    if (!CanBeTarget(o, p)) continue;
                    long f = PoachFee(c, p);
                    if (f > cap) continue;
                    double sc = PoachScore(c, p, wl);
                    if (best == null || sc > bs) { best = p; bs = sc; bo = o; bf = f; }
                    if (champ && (bestCh == null || sc > bc)) { bestCh = p; bc = sc; bco = o; bcf = f; }
                }
            }
            if (bestCh != null) { seller = bco; fee = bcf; return bestCh; }
            seller = bo; fee = bf;
            return best;
        }

        /// <summary>Puts an offer in front of the player (tests; normally made by the rounds).</summary>
        internal void SetIncoming(PoachOffer o) { _incoming = o; Waiting = TransferWait.PoachResponse; }

        /// <summary>The incoming offer the player has to answer, or null.</summary>
        public PoachOffer PendingIncoming => _incoming != null && _incoming.Accepted == null ? _incoming : null;

        /// <summary>The player answers the pending incoming offer: accept the fee, or retain with the raise (once per contract).</summary>
        public TransferError RespondPoach(bool accept)
        {
            var o = PendingIncoming;
            if (o == null) return TransferError.WrongStep;
            if (!accept && !o.CanRetain) return TransferError.NotAllowed;
            Resolve(o, accept);
            return TransferError.None;
        }

        /// <summary>Builds an offer (fee, salary at the buyer, retain salary, value, satisfaction); nothing changes yet.</summary>
        internal PoachOffer MakeOffer(int round, Club buyer, Club seller, Player p, long fee)
        {
            float r = Eco.DrawSalaryRandom(_w.SalaryStream(p, LeagueWorld.SalaryKind.Poach));
            long sal = Eco.Breakdown(p, X.poachContractYears, r).Total;
            var m = _w.Market(p);
            return new PoachOffer
            {
                Round = round, BuyerId = buyer.Id, SellerId = seller.Id, Player = p, Fee = fee, NewSalary = sal,
                RetainSalary = Math.Max((long)p.Salary, (long)Math.Round(sal * (double)X.retainMult)), Value = (long)Math.Round(Eco.Value(p)),
                Satisfaction = Eco.Satisfaction(p), CanRetain = !m.Retained,
            };
        }

        // Runs the AI rounds from the saved cursor; false = paused for the player's answer. The player poaches in the hub.
        private bool RunPoachRounds()
        {
            while (_poachRound <= X.poachOffersPerClub)
            {
                while (_poachIndex < _w.Clubs.Count)
                {
                    var c = _w.Clubs[_poachIndex++];
                    if (IsPlayer(c)) continue;
                    var p = AiPoachTarget(c, out var seller, out long fee);
                    if (p == null) continue;
                    var offer = MakeOffer(_poachRound, c, seller, p, fee);
                    _w.Market(offer.Player).OfferedYear = Year;
                    Offers.Add(offer);
                    if (IsPlayer(seller)) { _incoming = offer; return false; }
                    Resolve(offer, AiPoachResponse(seller, offer));
                }
                _poachRound++;
                _poachIndex = 0;
            }
            return true;
        }

        /// <summary>
        /// AI answer (transfer.md 4): wants a transfer -> accept; funds &lt; floor and fee >= 1.2 x value -> accept; else retain when
        /// not retained before, the retain salary &lt;= value / 1.5 and funds >= floor with the new bill; else accept. True = accept.
        /// </summary>
        public bool AiPoachResponse(Club seller, PoachOffer o)
        {
            var p = o.Player;
            if (_w.Market(p).WantsTransfer) return true;
            double value = Eco.Value(p);
            if (seller.Team.Funds < _w.Ai.Floor(seller) && o.Fee >= X.aiAcceptFee * value) return true;
            if (o.CanRetain && o.RetainSalary <= value / X.retainValueRatio
                && seller.Team.Funds >= FloorWith(seller, WageBill(seller) - p.Salary + o.RetainSalary)) return false;
            return true;
        }

        /// <summary>Applies an answer: accept (he moves, fee paid) or retain (raise, contract + 1, once per contract).</summary>
        internal void Resolve(PoachOffer o, bool accept)
        {
            o.Accepted = accept;
            var buyer = _w.Clubs[o.BuyerId];
            var seller = _w.Clubs[o.SellerId];
            var p = o.Player;
            var m = _w.Market(p);
            if (accept)
            {
                seller.Team.RemovePlayer(p);
                _w.PayIn(seller, o.Fee);
                buyer.Team.Funds -= o.Fee;
                p.Salary = (int)o.NewSalary;
                p.ContractYearsLeft = X.poachContractYears;
                p.ResetObservation();
                m.Retained = false; m.WantsTransfer = false; m.JoinedYear = Year;
                buyer.Team.AddPlayer(p);
                Lineup(seller); Lineup(buyer);
                _w.AddNews(new NewsItem { Kind = NewsKind.Poach, ClubId = buyer.Id, OtherClubId = seller.Id, OtherClubName = seller.Name, PlayerName = p.Name, Amount = o.Fee });
            }
            else
            {
                p.Salary = (int)o.RetainSalary;
                p.ContractYearsLeft += 1;
                m.Retained = true;
                _w.AddNews(new NewsItem { Kind = NewsKind.Retain, ClubId = seller.Id, OtherClubId = buyer.Id, OtherClubName = buyer.Name, PlayerName = p.Name, Amount = o.RetainSalary });
            }
            _w.Invalidate();
        }

        // ================================================================== 5. the hub

        private void OpenHub()
        {
            BuildLeagueLots();
            foreach (var c in _w.Clubs)
            {
                if (IsPlayer(c))
                {
                    // retirees the player chose to sell are listed with the default reserve (he may withdraw them)
                    foreach (var p in c.Team.Roster)
                        if (_w.Market(p).RetireSellYear == Year && !IsListed(p)) Lots.Add(ListedLot(c, p, false, ListedStartPrice(p), true));
                    EnsureLanesAvailable(c);
                }
                else AiListings(c);
            }
        }

        /// <summary>
        /// AI listings when the hub opens (league.md AI 转会期; at most max_listed, start price F2): 1 debt over the line -> the
        /// highest-paid listable starter; 2 funds &lt; floor -> the bench players with the lowest value / salary (2 when the roster
        /// is above 6); 3 retirees it chose to sell. Every listing keeps the AI guards (<see cref="CanList"/>).
        /// </summary>
        internal void AiListings(Club c)
        {
            var team = c.Team;
            var sell = new List<Player>();
            bool debt = c.Debt > Cfg.economy.debtLine * WageBill(c);
            if (debt)
            {
                var st = new List<Player>(team.Starters());
                st.Sort((a, b) => { int k = b.Salary.CompareTo(a.Salary); return k != 0 ? k : a.Id.CompareTo(b.Id); });
                foreach (var p in st) if (CanList(c, p, 0)) { sell.Add(p); break; }
            }
            else if (team.Funds < _w.Ai.Floor(c))
            {
                var bench = new List<Player>();
                foreach (var p in team.Roster) if (team.LaneOf(p) == null) bench.Add(p);
                bench.Sort((a, b) => { int k = (Eco.Value(a) / Math.Max(1, a.Salary)).CompareTo(Eco.Value(b) / Math.Max(1, b.Salary)); return k != 0 ? k : a.Id.CompareTo(b.Id); });
                int max = team.Roster.Count > Cfg.ai.fillRoster ? X.maxListed : 1;
                foreach (var p in bench)
                {
                    if (sell.Count >= max) break;
                    if (CanList(c, p, sell.Count)) sell.Add(p);
                }
            }
            var retirees = new List<Player>();
            foreach (var p in team.Roster) if (_w.Market(p).RetireSellYear == Year && !sell.Contains(p)) retirees.Add(p);
            retirees.Sort((a, b) => a.Id.CompareTo(b.Id));
            foreach (var p in retirees)
            {
                if (sell.Count >= X.maxListed) break;
                if (CanList(c, p, sell.Count)) sell.Add(p);
            }
            foreach (var p in sell)
                if (!IsListed(p)) Lots.Add(ListedLot(c, p, debt && sell.IndexOf(p) == 0 && !retirees.Contains(p), ListedStartPrice(p), retirees.Contains(p)));
            SortLots();
        }

        /// <summary>
        /// AI listing guards (league.md AI 转会期): after listing the roster keeps >= 5 players; never a lane's only adult main-lane
        /// starter; not a player who joined this year. <paramref name="alreadyListed"/> = players of this club listed before.
        /// </summary>
        public bool CanList(Club c, Player p, int alreadyListed)
        {
            if (c.Team.Roster.Count - alreadyListed - 1 < Cfg.ai.minRoster) return false;
            if (c.Team.LaneOf(p) != null && SoleAdultMain(c, p)) return false;
            return _w.Market(p).JoinedYear != Year;
        }

        private void BuildLeagueLots()
        {
            var youth = new List<Player>(); var mature = new List<Player>();
            foreach (var p in _w.FreeAgents) (_youth.Contains(p.Id) ? youth : mature).Add(p);
            youth.Sort((a, b) => { int k = Eco.PotentialEstimate(b).CompareTo(Eco.PotentialEstimate(a)); return k != 0 ? k : a.Id.CompareTo(b.Id); });
            mature.Sort((a, b) => { int k = b.GetLaneScore(b.MainLane).CompareTo(a.GetLaneScore(a.MainLane)); return k != 0 ? k : a.Id.CompareTo(b.Id); });
            for (int i = 0; i < X.lotsYouth && i < youth.Count; i++) Lots.Add(LeagueLot(youth[i], LotKind.Youth));
            for (int i = 0; i < X.lotsFree && i < mature.Count; i++) Lots.Add(LeagueLot(mature[i], LotKind.Free));
        }

        /// <summary>A league lot with its F2 start price (value_est x 0.4).</summary>
        internal AuctionLot LeagueLot(Player p, LotKind k)
        {
            long start = Round100(Eco.Value(p) * X.leagueStartFactor);
            return new AuctionLot { Player = p, Kind = k, StartPrice = start, Price = start };
        }

        /// <summary>F2 start price of a listed player: value x U(0.5, 0.8) (key "lot", year, player) x (0.85 + 0.1 x contract years).</summary>
        public long ListedStartPrice(Player p)
        {
            double u = X.listedStartMin + (X.listedStartMax - X.listedStartMin) * _w.Keys.U01("lot", Year, p.Id);
            return Round100(Eco.Value(p) * u * (X.listedContractBase + X.listedContractPerYear * Math.Max(0, p.ContractYearsLeft)));
        }

        /// <summary>A listed lot starting at <paramref name="start"/>.</summary>
        internal AuctionLot ListedLot(Club c, Player p, bool forced, long start, bool retiree = false)
        {
            if (forced) _w.AddNews(new NewsItem { Kind = NewsKind.ForcedListing, ClubId = c.Id, PlayerName = p.Name });
            return new AuctionLot { Player = p, Kind = LotKind.Listed, SellerId = c.Id, StartPrice = start, Price = start, Forced = forced, Retiree = retiree };
        }

        private void SortLots()
        {
            // order: listings, then youth, then free agents; each by start price (high first), ties player id
            Lots.Sort((a, b) =>
            {
                int k = ((int)a.Kind).CompareTo((int)b.Kind);
                if (k != 0) return k;
                k = b.StartPrice.CompareTo(a.StartPrice);
                return k != 0 ? k : a.Player.Id.CompareTo(b.Player.Id);
            });
        }

        /// <summary>True when <paramref name="p"/> is a listed lot that has not been auctioned yet.</summary>
        public bool IsListed(Player p)
        {
            foreach (var l in Lots) if (l.Kind == LotKind.Listed && l.Player == p && !l.Finished) return true;
            return false;
        }

        /// <summary>The player club's own listed lots (not auctioned yet).</summary>
        public List<AuctionLot> PlayerListings()
        {
            var list = new List<AuctionLot>();
            foreach (var l in Lots) if (l.SellerId == _player && _player >= 0 && !l.Finished) list.Add(l);
            return list;
        }

        /// <summary>Roster size with the listed (not yet auctioned) players counted as gone (transfer.md rev 4 名单限制).</summary>
        public int EffectiveRoster(Club c)
        {
            int n = c.Team.Roster.Count;
            foreach (var l in Lots) if (l.SellerId == c.Id && !l.Finished && c.Find(l.Player.Id) != null) n--;
            return n;
        }

        private List<Player> Leaving(Club c)
        {
            var list = new List<Player>();
            foreach (var l in Lots) if (l.SellerId == c.Id && !l.Finished) list.Add(l.Player);
            return list;
        }

        /// <summary>Lanes of the player club without an adult main-lane player once its listed players are gone.</summary>
        public List<string> PlayerMissingLanes() => Player == null ? new List<string>() : _w.MissingLanes(Player, Leaving(Player));

        private bool InHub => Active && Step == TransferStep.Hub && Waiting == TransferWait.Hub;

        private bool RoomForOne(Club c) => EffectiveRoster(c) + 1 <= Cfg.ai.maxRoster;

        private bool CanSellNow(Club c, Player p) => c.Find(p.Id) != null && _w.Market(p).JoinedYear != Year;

        /// <summary>
        /// The player lists one of his players for the auction with a reserve (= start price; null = the F2 default). Allowed until
        /// the auction runs; not a player who joined this year. No roster guard here: <see cref="Finish"/> checks the roster.
        /// </summary>
        public TransferError ListForAuction(long playerId, long? reserve = null)
        {
            if (!InHub) return TransferError.WrongStep;
            if (_auctionStarted) return TransferError.AuctionDone;
            var c = Player; var p = c.Find(playerId);
            if (p == null) return TransferError.Unknown;
            if (!CanSellNow(c, p) || IsListed(p)) return TransferError.NotAllowed;
            long start = reserve.HasValue ? Math.Max((long)X.priceRound, Round100(reserve.Value)) : ListedStartPrice(p);
            Lots.Add(ListedLot(c, p, false, start, _w.Market(p).RetireSellYear == Year));
            SortLots();
            EnsureLanesAvailable(c);
            return TransferError.None;
        }

        /// <summary>The player changes the reserve of one of his listings (before the auction).</summary>
        public TransferError SetReserve(long playerId, long reserve)
        {
            if (!InHub) return TransferError.WrongStep;
            if (_auctionStarted) return TransferError.AuctionDone;
            foreach (var l in Lots)
                if (l.SellerId == _player && l.Player.Id == playerId && !l.Finished)
                {
                    l.StartPrice = l.Price = Math.Max((long)X.priceRound, Round100(reserve));
                    SortLots();
                    return TransferError.None;
                }
            return TransferError.Unknown;
        }

        /// <summary>The player withdraws one of his listings (before the auction).</summary>
        public TransferError Unlist(long playerId)
        {
            if (!InHub) return TransferError.WrongStep;
            if (_auctionStarted) return TransferError.AuctionDone;
            int i = Lots.FindIndex(l => l.SellerId == _player && l.Player.Id == playerId && !l.Finished);
            if (i < 0) return TransferError.Unknown;
            Lots.RemoveAt(i);
            return TransferError.None;
        }

        /// <summary>
        /// transfer F5 free-market buyer: the first AI club in id order (not the seller) with need >= 0.5 for his lane, room for one
        /// more, funds - value >= floor, and value &lt;= its F4 max bid with U = 1. Null = no buyer.
        /// </summary>
        public Club FreeMarketBuyer(Player p, int sellerId)
        {
            double value = Eco.Value(p);
            foreach (var c in _w.Clubs)
            {
                if (c.Id == sellerId || (Active && c.Id == _player)) continue;
                float need = Need(c, p.MainLane);
                if (need < 0.5f || c.Team.Roster.Count + 1 > Cfg.ai.maxRoster) continue;
                if (c.Team.Funds - value < _w.Ai.Floor(c)) continue;
                if (value > MaxBid(value, need, c.Personality.Aggression, c.Personality.OffBid, 1.0)) continue;
                return c;
            }
            return null;
        }

        // Moves p from seller to buyer at price (contract and salary unchanged).
        private void SellTo(Club seller, Club buyer, Player p, long price, bool afterAuction)
        {
            seller.Team.RemovePlayer(p);
            _w.PayIn(seller, price);
            buyer.Team.Funds -= price;
            p.ResetObservation();
            var m = _w.Market(p);
            m.JoinedYear = Year; m.WantsTransfer = false;
            buyer.Team.AddPlayer(p);
            Lineup(seller); Lineup(buyer);
            MarketSales.Add(new MarketSale { SellerId = seller.Id, BuyerId = buyer.Id, Player = p, Price = price, AfterAuction = afterAuction });
            _w.AddNews(new NewsItem { Kind = NewsKind.FreeMarketSale, ClubId = buyer.Id, OtherClubId = seller.Id, OtherClubName = seller.Name, PlayerName = p.Name, Amount = price });
            _w.Invalidate();
        }

        /// <summary>
        /// The player puts one of his players on the free market (transfer.md 5): an F5 buyer takes him at once at his value
        /// (<paramref name="buyerId"/>); <see cref="TransferError.NoBuyer"/> when nobody wants him -- then he may stay or be sold to
        /// the league with <see cref="SellToLeague"/>. Not a player who joined this year or one listed for the auction.
        /// </summary>
        public TransferError SellOnFreeMarket(long playerId, out int buyerId)
        {
            buyerId = -1;
            if (!InHub) return TransferError.WrongStep;
            var c = Player; var p = c.Find(playerId);
            if (p == null) return TransferError.Unknown;
            if (!CanSellNow(c, p) || IsListed(p)) return TransferError.NotAllowed;
            var b = FreeMarketBuyer(p, c.Id);
            if (b == null) { _noBuyer.Add(p.Id); return TransferError.NoBuyer; }
            buyerId = b.Id;
            SellTo(c, b, p, (long)Math.Round(Eco.Value(p)), false);
            EnsureLanesAvailable(c);
            return TransferError.None;
        }

        /// <summary>The player sells a player nobody bought on the free market to the league at value x fire_sale (into the pool).</summary>
        public TransferError SellToLeague(long playerId)
        {
            if (!InHub) return TransferError.WrongStep;
            var c = Player; var p = c.Find(playerId);
            if (p == null) return TransferError.Unknown;
            if (!_noBuyer.Contains(p.Id) || IsListed(p)) return TransferError.NotAllowed;
            long price = _w.SellToLeague(c, p);
            _w.Market(p).LockedYear = Year;
            MarketSales.Add(new MarketSale { SellerId = c.Id, Player = p, Price = price });
            Lineup(c);
            EnsureLanesAvailable(c);
            return TransferError.None;
        }

        /// <summary>True when the free market found no buyer for <paramref name="p"/> this window (the league option is open).</summary>
        public bool NoBuyerFound(Player p) => p != null && _noBuyer.Contains(p.Id);

        /// <summary>AI starters the player club may poach now (guards; funds >= fee; room for one more), best rated first.</summary>
        public List<PoachOffer> PlayerPoachTargets()
        {
            var list = new List<PoachOffer>();
            var me = Player;
            if (me == null || !RoomForOne(me)) return list;
            foreach (var o in _w.Clubs)
            {
                if (o == me) continue;
                foreach (var p in o.Team.Starters())
                {
                    if (!CanBeTarget(o, p)) continue;
                    long fee = PoachFee(me, p);
                    if (fee > me.Team.Funds) continue;
                    list.Add(MakeOffer(0, me, o, p, fee));
                }
            }
            list.Sort((a, b) => b.Player.GetLaneScore(b.Player.MainLane).CompareTo(a.Player.GetLaneScore(a.Player.MainLane)));
            return list;
        }

        /// <summary>
        /// The player makes a poach offer in the hub (any number, one per target and year): the AI answers by its rule at once.
        /// Returns the resolved offer (Accepted = true: he joined; false: his club retained him), or null with <paramref name="error"/>.
        /// </summary>
        public PoachOffer Poach(long playerId, out TransferError error)
        {
            error = TransferError.None;
            if (!InHub) { error = TransferError.WrongStep; return null; }
            var me = Player;
            if (!RoomForOne(me)) { error = TransferError.RosterFull; return null; }
            Club seller = null; Player p = null;
            foreach (var o in _w.Clubs) { if (o == me) continue; var q = o.Find(playerId); if (q != null) { seller = o; p = q; } }
            if (p == null) { error = TransferError.Unknown; return null; }
            if (!CanBeTarget(seller, p)) { error = TransferError.NotAllowed; return null; }
            long fee = PoachFee(me, p);
            if (fee > me.Team.Funds) { error = TransferError.Funds; return null; }
            var offer = MakeOffer(0, me, seller, p, fee);
            _w.Market(p).OfferedYear = Year;
            Offers.Add(offer);
            Resolve(offer, AiPoachResponse(seller, offer));
            return offer;
        }

        /// <summary>Free agents the player may sign now (league lots before the auction and this window's locked players excluded).</summary>
        public List<Player> SignablePool()
        {
            var list = new List<Player>();
            foreach (var p in _w.FreeAgents) if (Signable(p)) list.Add(p);
            list.Sort((a, b) => { int k = b.GetLaneScore(b.MainLane).CompareTo(a.GetLaneScore(a.MainLane)); return k != 0 ? k : a.Id.CompareTo(b.Id); });
            return list;
        }

        // Unsold league lots and players sold to the league are locked this window; league lots cannot be signed before the auction.
        private bool Signable(Player p)
        {
            if (_w.Market(p).LockedYear == Year) return false;
            if (!_auctionDone) foreach (var l in Lots) if (l.SellerId < 0 && l.Player == p) return false;
            return true;
        }

        /// <summary>The player signs a free agent for 1-3 years (signing salary); room for one more (listed players count as gone).</summary>
        public TransferError SignFree(long playerId, int years = 0)
        {
            if (!InHub) return TransferError.WrongStep;
            if (years == 0) years = X.resignContract;
            if (years < 1 || years > 3) return TransferError.BadYears;
            var c = Player;
            if (!RoomForOne(c)) return TransferError.RosterFull;
            Player p = null;
            foreach (var q in _w.FreeAgents) if (q.Id == playerId) p = q;
            if (p == null) return TransferError.Unknown;
            if (!Signable(p)) return TransferError.NotAllowed;
            SignResign(c, p, years);
            return TransferError.None;
        }

        /// <summary>The salary a free agent would ask from the player club now (2 years; the same keyed R as the signing).</summary>
        public SalaryBreakdown ResignAsk(Player p) => Eco.Breakdown(p, X.resignContract, Eco.DrawSalaryRandom(_w.Keys.Stream("sal", _w.Year, p.Id)));

        /// <summary>Lanes the player club already scouted this window.</summary>
        public HashSet<string> ScoutedLanes(int clubId)
        {
            var set = new HashSet<string>();
            foreach (var s in Scouted) if (s.ClubId == clubId) set.Add(s.Lane);
            return set;
        }

        /// <summary>True when the player club may scout <paramref name="lane"/> now (once per lane; room for one more).</summary>
        public bool PlayerCanScout(string lane) => InHub && _w.Players.FindLane(lane) != null && RoomForOne(Player) && !ScoutedLanes(_player).Contains(lane);

        /// <summary>The player scouts a lane (talent.md: once per lane and window; costs scout_cost now, funds may go negative).</summary>
        public TransferError Scout(string lane)
        {
            if (!InHub) return TransferError.WrongStep;
            if (_w.Players.FindLane(lane) == null) return TransferError.Unknown;
            if (ScoutedLanes(_player).Contains(lane)) return TransferError.NotAllowed;
            if (!RoomForOne(Player)) return TransferError.RosterFull;
            DoScout(Player, lane);
            return TransferError.None;
        }

        /// <summary>True for a player scouted this window: his rating and value stay hidden until the new season (talent.md 全国选拔).</summary>
        public bool IsScouted(Player p)
        {
            foreach (var s in Scouted) if (s.Player == p) return true;
            return false;
        }

        // A rookie who joined the player club this window: scouted, or a youth lot it won.
        private bool IsPlayerRookie(Player p)
        {
            foreach (var s in Scouted) if (s.ClubId == _player && s.Player == p) return true;
            foreach (var l in Lots) if (l.Kind == LotKind.Youth && l.Sold && l.TopBidder == _player && l.Player == p) return true;
            return false;
        }

        /// <summary>True while a rookie joining the player club may still get his one new name (talent.md 改名).</summary>
        public bool CanRename(Player p) => InHub && p != null && !_renamed.Contains(p.Id) && IsPlayerRookie(p);

        /// <summary>The one rename of a joining rookie: NotAllowed for anyone else or a second time, Unknown for a refused name.</summary>
        public TransferError RenameRookie(long playerId, string name)
        {
            if (!InHub) return TransferError.WrongStep;
            var p = Player.Find(playerId);
            if (!CanRename(p)) return TransferError.NotAllowed;
            if (!_w.RenamePlayer(p, name)) return TransferError.Unknown;
            _renamed.Add(p.Id);
            return TransferError.None;
        }

        private void DoScout(Club c, string lane)
        {
            Scouted.Add((c.Id, lane, _w.Scout(c, lane)));
            Lineup(c);
        }

        /// <summary>The player enters the auction (once per window): his listings and the league lots are auctioned now.</summary>
        public TransferError EnterAuction()
        {
            if (!InHub) return TransferError.WrongStep;
            if (_auctionStarted) return TransferError.AuctionDone;
            StartAuction(true);
            return Continue();
        }

        /// <summary>None when the player club may finish ("完成转会"): 5..8 players and every lane with an adult main-lane player, listed players counted as gone.</summary>
        public TransferError CanFinish()
        {
            var c = Player;
            if (c == null) return TransferError.None;
            int n = EffectiveRoster(c);
            if (n < Cfg.ai.minRoster || PlayerMissingLanes().Count > 0) return TransferError.IncompleteRoster;
            if (n > Cfg.ai.maxRoster) return TransferError.RosterFull;
            return TransferError.None;
        }

        /// <summary>"完成转会": runs the auction if it did not run yet (the player does not bid), then the AI scouting and re-signing.</summary>
        public TransferError Finish()
        {
            if (!InHub) return TransferError.WrongStep;
            var e = CanFinish();
            if (e != TransferError.None) return e;
            _finishRequested = true;
            Waiting = TransferWait.None;
            return Continue();
        }

        // talent.md: an empty pool generates an emergency player, so a missing lane always has a candidate for the player.
        private void EnsureLanesAvailable(Club c)
        {
            foreach (var lane in _w.MissingLanes(c, Leaving(c)))
            {
                if (_w.BestFree(new[] { lane }, q => Signable(q) && c.Team.CanStart(q)) != null) continue;
                var rng = _w.Keys.Stream("emg", Year, -1, c.Id, _w.Talent.NextId);
                int age = Cfg.talent.emergencyAge;
                _w.FreeAgents.Add(_w.Talent.Generate(rng, lane, age, age, _w.Talent.SupplyMean(_w.LeaguePopularity()), 0f));
            }
        }

        // ================================================================== 5a. auction

        private void StartAuction(bool playerSeated)
        {
            _auctionStarted = true;
            _playerSeated = playerSeated && Active;
            SortLots();
            Step = TransferStep.Auction;
        }

        /// <summary>F4 AI max bid: value x (0.9 + 0.5 need) x (1 + 0.2 aggression) x (1 + offset) x U(0.9, 1.1) (key "bid", year, club, player).</summary>
        public double AiMaxBid(Club c, Player p)
        {
            double u = 1.0 - X.bidNoise + 2.0 * X.bidNoise * _w.Keys.U01("bid", Year, c.Id, p.Id);
            return MaxBid(Eco.Value(p), Need(c, p.MainLane), c.Personality.Aggression, c.Personality.OffBid, u);
        }

        /// <summary>F4 with every input given: value x (0.9 + 0.5 need) x (1 + 0.2 aggression) x (1 + offset) x u.</summary>
        public double MaxBid(double value, float need, float aggression, float offset, double u)
            => value * (X.bidBase + X.bidNeed * need) * (1.0 + X.bidAggression * aggression) * (1.0 + offset) * u;

        /// <summary>
        /// AI bidding test (transfer.md 5a): raise when price + step &lt;= max bid, funds - bid >= reserve and the roster stays &lt;= 8.
        /// </summary>
        public bool AiRaises(double maxBid, long price, long funds, double reserve, int roster)
        {
            long bid = price + Step3(price);
            return bid <= maxBid && funds - bid >= reserve && roster + 1 <= Cfg.ai.maxRoster;
        }

        /// <summary>need = 1 (no main-lane player or the club's weakest lane), 0.5 (one main-lane player), else 0.</summary>
        public float Need(Club c, string lane)
        {
            int n = 0;
            foreach (var p in c.Team.Roster) if (p.MainLane == lane) n++;
            if (n == 0 || lane == _w.WeakestLane(c)) return 1f;
            return n == 1 ? 0.5f : 0f;
        }

        /// <summary>F3 bid step: round100(max(step_min, step_pct x price)).</summary>
        public long Step3(long price) => Round100(Math.Max(X.stepMin, X.stepPct * (double)price));

        /// <summary>Rounds to the price unit (100 yuan), halves up.</summary>
        public long Round100(double v) => (long)(Math.Floor(v / X.priceRound + 0.5) * X.priceRound);

        /// <summary>The cheapest league lot's first bid (start + step); long.MaxValue without lots.</summary>
        public long MinLotFirstBid()
        {
            long m = long.MaxValue;
            foreach (var l in Lots) if (l.SellerId < 0) m = Math.Min(m, l.StartPrice + Step3(l.StartPrice));
            return m;
        }

        /// <summary>The lot being bid on (when <see cref="Waiting"/> is AuctionBid), else null.</summary>
        public AuctionLot CurrentLot => Step == TransferStep.Auction && _lotIndex < Lots.Count ? Lots[_lotIndex] : null;

        /// <summary>The player's auto-bid limit per lot (player id -> X).</summary>
        private readonly Dictionary<long, long> _autoBid = new Dictionary<long, long>();
        private readonly HashSet<long> _renamed = new HashSet<long>();
        private int _playerAction; // 0 none, 1 raise once, 2 exit

        /// <summary>Seats the player club in the auction without the hub (tests).</summary>
        internal void SeatPlayer() => _playerSeated = true;

        /// <summary>Sets the player's auto-bid limit on a lot directly (tests).</summary>
        internal void SetAutoBid(long playerId, long limit) => _autoBid[playerId] = limit;

        /// <summary>The player raises once on the running lot.</summary>
        public TransferError BidRaise() => BidAction(1, 0);

        /// <summary>The player leaves the running lot.</summary>
        public TransferError BidExit() => BidAction(2, 0);

        /// <summary>The player bids automatically up to <paramref name="limit"/> on the running lot (raise while price + step &lt;= X).</summary>
        public TransferError BidAuto(long limit) => BidAction(3, limit);

        private TransferError BidAction(int a, long limit)
        {
            if (Waiting != TransferWait.AuctionBid) return TransferError.WrongStep;
            var lot = CurrentLot;
            if (a == 1 && !PlayerCanBid(lot)) return !RoomForOne(Player) ? TransferError.RosterFull : TransferError.Funds;
            if (a == 3) _autoBid[lot.Player.Id] = limit;
            else _playerAction = a;
            Waiting = TransferWait.None;
            return TransferError.None;
        }

        /// <summary>The next bid on a lot (current price + step).</summary>
        public long NextBid(AuctionLot lot) => lot.Price + Step3(lot.Price);

        /// <summary>True when the player club can afford and hold the next bid on <paramref name="lot"/> (listed players count as gone).</summary>
        public bool PlayerCanBid(AuctionLot lot)
            => lot != null && Player != null && RoomForOne(Player) && Player.Team.Funds >= NextBid(lot);

        /// <summary>Seats the bidders of a lot (every AI club except the seller with roster &lt; 8, the player club when it entered; popularity order) and their F4 limits.</summary>
        internal void OpenLot(AuctionLot lot)
        {
            var parts = new List<Club>();
            foreach (var c in _w.Clubs)
            {
                if (c.Id == lot.SellerId) continue;
                if (IsPlayer(c) ? !_playerSeated || !RoomForOne(c) : c.Team.Roster.Count >= Cfg.ai.maxRoster) continue;
                parts.Add(c);
            }
            parts.Sort((a, b) => { int k = b.Team.ClubPopularity.CompareTo(a.Team.ClubPopularity); return k != 0 ? k : a.Id.CompareTo(b.Id); });
            foreach (var c in parts)
            {
                lot.InClubs.Add(c.Id);
                if (!IsPlayer(c)) lot.Limits[c.Id] = AiMaxBid(c, lot.Player);
            }
            lot.Cursor = 0; lot.RaisedThisRound = false; lot.Price = lot.StartPrice;
        }

        // Runs lots from the cursor; false = waiting for the player's bid decision.
        private bool RunAuction()
        {
            while (_lotIndex < Lots.Count)
            {
                var lot = Lots[_lotIndex];
                if (!lot.Opened)
                {
                    lot.Opened = true;
                    bool valid = lot.SellerId >= 0 ? _w.Clubs[lot.SellerId].Find(lot.Player.Id) != null : _w.FreeAgents.Contains(lot.Player);
                    if (!valid) { lot.Finished = true; lot.TopBidder = -1; _lotIndex++; continue; }
                    OpenLot(lot);
                }
                if (!RunLot(lot)) return false;
                _lotIndex++;
            }
            return true;
        }

        /// <summary>Runs the open-cry rounds of a lot; false = waiting for the player.</summary>
        internal bool RunLot(AuctionLot lot)
        {
            while (!lot.Finished)
            {
                while (lot.Cursor < lot.InClubs.Count)
                {
                    int id = lot.InClubs[lot.Cursor];
                    var c = _w.Clubs[id];
                    if (id == lot.TopBidder) { lot.Cursor++; continue; }
                    long bid = NextBid(lot);
                    bool ok;
                    if (IsPlayer(c))
                    {
                        if (_autoBid.TryGetValue(lot.Player.Id, out long lim)) ok = bid <= lim && PlayerCanBid(lot);
                        else if (_playerAction == 0) return false; // ask the player
                        else ok = _playerAction == 1 && PlayerCanBid(lot);
                        _playerAction = 0;
                    }
                    else
                    {
                        double reserve = X.reserveSegments * c.WagesPerSegment(_w.SegmentsPerYear);
                        if (!lot.Limits.ContainsKey(id)) lot.Limits[id] = AiMaxBid(c, lot.Player);
                        ok = AiRaises(lot.Limits[id], lot.Price, c.Team.Funds, reserve, c.Team.Roster.Count);
                    }
                    if (ok)
                    {
                        lot.Price = bid; lot.TopBidder = id; lot.RaisedThisRound = true; lot.Bidders.Add(id);
                        lot.Cursor++;
                    }
                    else lot.InClubs.RemoveAt(lot.Cursor);
                }
                if (!lot.RaisedThisRound) { FinishLot(lot); break; }
                lot.Cursor = 0; lot.RaisedThisRound = false;
            }
            return true;
        }

        private void FinishLot(AuctionLot lot)
        {
            lot.Finished = true;
            var p = lot.Player;
            if (lot.TopBidder < 0)
            {
                if (lot.SellerId < 0) _w.Market(p).LockedYear = Year;
                return; // unsold listings: ResolveUnsold after the last lot
            }
            var w = _w.Clubs[lot.TopBidder];
            w.Team.Funds -= lot.Price;
            if (lot.SellerId < 0)
            {
                _w.Sign(w, p, lot.Kind == LotKind.Youth ? X.auctionYouthContract : X.auctionFreeContract, LeagueWorld.SalaryKind.Auction);
                _w.News.RemoveAt(_w.News.Count - 1); // the generic signing line is replaced by the auction line
            }
            else
            {
                var s = _w.Clubs[lot.SellerId];
                s.Team.RemovePlayer(p);
                _w.PayIn(s, lot.Price);
                p.ResetObservation();
                var m = _w.Market(p);
                m.JoinedYear = Year; m.WantsTransfer = false;
                w.Team.AddPlayer(p);
                Lineup(s);
            }
            Lineup(w);
            _w.AddNews(new NewsItem
            {
                Kind = NewsKind.AuctionBuy, ClubId = w.Id, OtherClubId = lot.SellerId,
                OtherClubName = lot.SellerId >= 0 ? _w.Clubs[lot.SellerId].Name : "", PlayerName = p.Name, Amount = lot.Price,
            });
            _w.Invalidate();
        }

        /// <summary>
        /// transfer.md 5a (rev 4): every unsold listing goes to the free market (F5 buyer at the value), else to the league at
        /// value x fire_sale (locked this window). The player's always go (they were counted as gone); an AI listing stays when
        /// the league sale would break its guards (roster &lt; 5 or last main-lane player).
        /// </summary>
        internal void ResolveUnsold()
        {
            foreach (var lot in Lots)
            {
                if (lot.SellerId < 0 || lot.Sold) continue;
                var seller = _w.Clubs[lot.SellerId];
                var p = lot.Player;
                if (seller.Find(p.Id) == null) continue;
                var buyer = FreeMarketBuyer(p, seller.Id);
                if (buyer != null) { SellTo(seller, buyer, p, (long)Math.Round(Eco.Value(p)), true); continue; }
                long price = _w.Economy.FireSalePrice(p);
                bool sold;
                if (IsPlayer(seller)) { _w.SellToLeague(seller, p); sold = true; }
                else sold = _w.SellUnsoldToLeague(seller, p);
                if (sold)
                {
                    _w.Market(p).LockedYear = Year;
                    UnsoldSales.Add((seller.Id, p, price));
                    MarketSales.Add(new MarketSale { SellerId = seller.Id, Player = p, Price = price, AfterAuction = true });
                    Lineup(seller);
                }
                else UnsoldKept.Add((seller.Id, p));
            }
            if (Player != null && Active) EnsureLanesAvailable(Player);
        }

        // ================================================================== 6. finish: AI scouting and re-signing

        /// <summary>
        /// AI scouting at the finish (league.md AI 转会期; at most ai_scout_max): roster &lt;= 7 and funds - scout_cost >= floor ->
        /// scout a lane without an adult main-lane player, else the weakest lane. Returns the lane or null.
        /// </summary>
        public string AiScoutLane(Club c)
        {
            if (c.Team.Roster.Count > Cfg.ai.maxRoster - 1) return null;
            if (c.Team.Funds - Cfg.talent.scoutCost < _w.Ai.Floor(c)) return null;
            var missing = _w.MissingLanes(c);
            return missing.Count > 0 ? missing[0] : _w.WeakestLane(c);
        }

        private void RunFinish()
        {
            foreach (var c in _w.Clubs)
            {
                if (IsPlayer(c)) { Lineup(c); continue; }
                for (int i = 0; i < X.aiScoutMax; i++)
                {
                    string lane = AiScoutLane(c);
                    if (lane == null || ScoutedLanes(c.Id).Contains(lane)) break;
                    DoScout(c, lane);
                }
                AiResign(c);
                _w.Ai.PickLineup(c);
            }
            // pool cap after re-signing: this window's locked players neither count nor go
            var counted = new List<Player>();
            foreach (var p in _w.FreeAgents) if (_w.Market(p).LockedYear != Year) counted.Add(p);
            foreach (var p in _w.Talent.ApplyPoolCap(counted, null)) { _w.FreeAgents.Remove(p); Retired.Add(p); }
            foreach (var c in _w.Clubs) if (!IsPlayer(c)) _w.Ai.PickLineup(c); else Lineup(c);
        }

        /// <summary>
        /// AI re-sign (transfer.md 6): empty lanes first, then to resign_target (weakest lane first), signing the best-rated
        /// signable adult while funds >= 0; then, ignoring funds, until >= 5 players and every lane has an adult main-lane player.
        /// </summary>
        internal void AiResign(Club c)
        {
            var team = c.Team;
            int max = Cfg.ai.maxRoster;
            Func<Player, bool> ok = q => Signable(q) && team.CanStart(q);
            foreach (var lane in _w.MissingLanes(c))
            {
                if (team.Roster.Count >= max) break;
                if (team.Funds < 0) break;
                var p = _w.BestFree(new[] { lane }, ok);
                if (p != null) SignResign(c, p, X.resignContract);
            }
            while (team.Roster.Count < X.resignTarget && team.Funds >= 0)
            {
                var p = _w.BestFree(new[] { _w.WeakestLane(c) }, ok) ?? _w.BestFree(null, ok);
                if (p == null) break;
                SignResign(c, p, X.resignContract);
            }
            while (team.Roster.Count < Cfg.ai.minRoster || _w.MissingLanes(c).Count > 0)
            {
                if (team.Roster.Count >= max && !_w.ReleaseForRoom(c)) break;
                var missing = _w.MissingLanes(c);
                var p = missing.Count > 0 ? _w.BestFree(missing, ok) : _w.BestFree(null, ok);
                if (p == null)
                {
                    if (team.Roster.Count >= Cfg.ai.minRoster && missing.Count == 0) break;
                    _w.EmergencySign(c);
                    continue;
                }
                SignResign(c, p, X.resignContract);
            }
        }

        private void SignResign(Club c, Player p, int years)
        {
            _w.Sign(c, p, years);
            Resigned.Add((c.Id, p));
            if (!IsPlayer(c)) _w.Ai.PickLineup(c);
            else Lineup(c);
        }

        // ================================================================== helpers

        /// <summary>True when <paramref name="p"/> is the only main-lane player of his lane in the club.</summary>
        public bool SoleMain(Club c, Player p)
        {
            int n = 0;
            foreach (var q in c.Team.Roster) if (q.MainLane == p.MainLane) n++;
            return n <= 1;
        }

        /// <summary>True when <paramref name="p"/> is an adult and the only adult main-lane player of his lane in the club.</summary>
        public bool SoleAdultMain(Club c, Player p)
        {
            if (!c.Team.CanStart(p)) return false;
            int n = 0;
            foreach (var q in c.Team.Roster) if (q.MainLane == p.MainLane && c.Team.CanStart(q)) n++;
            return n <= 1;
        }

        /// <summary>Sum of the club's salaries (yearly wage bill).</summary>
        public static long WageBill(Club c)
        {
            long s = 0;
            foreach (var p in c.Team.Roster) s += p.Salary;
            return s;
        }

        private double FloorWith(Club c, long bill)
        {
            var a = Cfg.ai;
            return (a.floorBase + a.floorFrugal * c.Personality.Frugality + c.Personality.OffCash) * bill / (double)_w.SegmentsPerYear;
        }

        /// <summary>The player club's funds runway: segments of wages the funds cover ("还能撑几个赛段"); int.MaxValue without wages.</summary>
        public static int Runway(Club c, int segmentsPerYear)
        {
            double w = c.WagesPerSegment(segmentsPerYear);
            if (w <= 0) return int.MaxValue;
            return c.Team.Funds <= 0 ? 0 : (int)Math.Floor(c.Team.Funds / w);
        }
    }
}
