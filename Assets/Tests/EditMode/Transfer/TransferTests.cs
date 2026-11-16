using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using EsportsManager.Leagues;
using EsportsManager.Players;
using EsportsManager.Session;
using NUnit.Framework;
using static EsportsManager.Tests.Leagues.LeagueTestFactory;
using static EsportsManager.Tests.Transfer.TransferTestKit;

namespace EsportsManager.Tests.Transfer
{
    /// <summary>
    /// Story 005 / rev 4: design/gdd/transfer.md rev 4 acceptance criteria 1-19 (AC15 = screenshots in production/qa/evidence),
    /// talent.md rev 4 retirement requests and scouting, league.md AI 转会期, and the warm-up -> year 1 -> window -> year 2 run.
    /// </summary>
    public class TransferTests
    {
        private static LeagueWorld W(long seed = Seed) => World(seed, null, false);

        private static Player StarterWithMate(LeagueWorld w, Club c, out Player mate)
        {
            // a main-lane starter who is NOT his lane's only main-lane player (a bench mate of the same lane is added)
            var p = c.Team.Starters().First(s => c.Team.LaneOf(s) == s.MainLane);
            mate = AddPlayer(w, c, p.MainLane, 22, 40f);
            return p;
        }

        // ------------------------------------------------------------ AC1 rollover

        [Test]
        public void Rollover_AgesDeclineByPreIncrementBand_ContractToZeroEntersRenewal()
        {
            var w = W();
            var c = w.Clubs[0];
            string lane = w.Players.lanes[0].id;
            int[] ages = { 26, 27, 29, 31 };
            float[] decline = { 0, 1, 2, 4 };
            var ps = ages.Select((a, i) => AddPlayer(w, c, lane, a, 60f, contract: i == 0 ? 1 : 2)).ToList();
            var win = new TransferWindow(w, 0, c.Id);
            win.Continue();
            foreach (var r in win.Retirements.Where(r => r.ClubId == c.Id && r.Answer == null).ToList()) win.AnswerRetirement(r.Player.Id, RetireAnswer.Retain);
            win.Continue();
            Assert.AreEqual(TransferStep.Renewal, win.Step, "no renegotiation step any more (economy F6 rev 4)");
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(ages[i] + 1, ps[i].Age);
                Assert.AreEqual(60f - decline[i], ps[i].GetDimension(lane, 0), 1e-4f, "decline by the age band before + 1");
            }
            Assert.AreEqual(0, ps[0].ContractYearsLeft);
            TransferTestKit.AdvanceTo(win, w, TransferWait.Renewal);
            Assert.IsTrue(win.Renewals.Any(r => r.Player == ps[0] && r.ClubId == c.Id), "contract 1 -> 0 enters the renewal step");
        }

        // ------------------------------------------------------------ AC2 AI renewals

        private static RenewalCase Case(Club c, Player p, long ask) => new RenewalCase { ClubId = c.Id, Player = p, OldSalary = p.Salary, Ask = new[] { ask, ask, ask } };

        [Test]
        public void AiRenewal_StarterAtFundsZero_BenchByValueRatio_Age29NeedsBenchTest()
        {
            var w = W();
            var c = w.Clubs[0];
            c.Personality.OffRenew = 0f;
            var win = new TransferWindow(w, 0, -1);
            double wi = w.Economy.WageIndex;
            // starter, funds >= 0 -> renews, years by age
            var st = StarterWithMate(w, c, out var mate);
            c.Team.Funds = 0;
            var rc = Case(c, st, 50000);
            win.DecideAiRenewal(c, rc);
            Assert.AreEqual(win.AiRenewYears(st.Age), rc.Years);
            // starter at funds < 0 -> released
            var st2 = c.Team.Starters().First(s => s != st);
            c.Team.Funds = -1;
            var rc2 = Case(c, st2, 50000);
            win.DecideAiRenewal(c, rc2);
            Assert.AreEqual(0, rc2.Years);
            Assert.Contains(st2, w.FreeAgents);
            // bench: value / (salary / WI) 1.1 -> renew, 0.9 -> release (bench_renew 1.0)
            c.Team.Funds = 50_000_000;
            double v = w.Economy.Value(mate);
            var b1 = Case(c, mate, (long)Math.Round(v * wi / 1.1));
            win.DecideAiRenewal(c, b1);
            Assert.AreEqual(win.AiRenewYears(mate.Age), b1.Years);
            var mate2 = AddPlayer(w, c, mate.MainLane, 22, 40f);
            double v2 = w.Economy.Value(mate2);
            var b2 = Case(c, mate2, (long)Math.Round(v2 * wi / 0.9));
            win.DecideAiRenewal(c, b2);
            Assert.AreEqual(0, b2.Years);
            // 29-year-old starter who is not his lane's only main-lane player: needs the bench test
            var old = AddPlayer(w, c, st.MainLane, 29, 70f);
            c.Team.SetStarter(st.MainLane, old);
            double vo = w.Economy.Value(old);
            var o1 = Case(c, old, (long)Math.Round(vo * wi / 0.9));
            win.DecideAiRenewal(c, o1);
            Assert.AreEqual(0, o1.Years, "29 + not sole: 0.9 fails the bench test");
            var old2 = AddPlayer(w, c, st.MainLane, 29, 70f);
            c.Team.SetStarter(st.MainLane, old2);
            var o2 = Case(c, old2, (long)Math.Round(w.Economy.Value(old2) * wi / 1.1));
            win.DecideAiRenewal(c, o2);
            Assert.AreEqual(1, o2.Years, ">= 28 renews 1 year");
        }

        // ------------------------------------------------------------ AC3 retain raise

        [Test]
        public void Retain_WhenBuyerOfferTimes1_1IsBelowCurrentSalary_KeepsCurrentSalary()
        {
            // Arrange: a player already paid far above what the buyer would pay him
            var w = W();
            var me = w.Clubs[0]; var buyer = w.Clubs[1];
            var win = new TransferWindow(w, 0, me.Id);
            var p = me.Team.Starters()[0];
            p.Salary = 5000000;
            // Act
            var o = win.MakeOffer(1, buyer, me, p, 123400);
            // Assert: retaining never lowers the salary (user decision 2026-10-29)
            Assert.Less(o.NewSalary * 1.1, 5000000.0);
            Assert.AreEqual(5000000L, o.RetainSalary);
        }

        [Test]
        public void PlayerRetain_SalaryIsBuyerSigningTimes1_1_ContractPlusOne_SecondOfferOnlyAccept()
        {
            var w = W();
            var me = w.Clubs[0]; var buyer = w.Clubs[1];
            var win = new TransferWindow(w, 0, me.Id);
            var p = me.Team.Starters()[0];
            w.Market(p).Honor = 80f;
            var o = win.MakeOffer(1, buyer, me, p, 123400);
            float r = w.Economy.DrawSalaryRandom(w.SalaryStream(p, LeagueWorld.SalaryKind.Poach));
            Assert.AreEqual(w.Economy.Breakdown(p, 2, r).Total, o.NewSalary, "buyer's signing salary (2 years, own honor)");
            long withR1 = w.Economy.Breakdown(p, 2, 1f).Total;
            Assert.AreEqual(Math.Round(w.Economy.MarketSalary(p) * w.Economy.YearFactor(p.Age, 2)), withR1, 1.0, "R injected 1 = F1 x F5");
            Assert.AreEqual(Math.Max((long)p.Salary, (long)Math.Round(o.NewSalary * 1.1)), o.RetainSalary);
            int contract = p.ContractYearsLeft;
            win.SetIncoming(o);
            Assert.AreEqual(TransferError.None, win.RespondPoach(false));
            Assert.AreEqual(o.RetainSalary, p.Salary);
            Assert.AreEqual(contract + 1, p.ContractYearsLeft);
            Assert.IsNotNull(me.Find(p.Id));
            var o2 = win.MakeOffer(2, buyer, me, p, 123400);
            Assert.IsFalse(o2.CanRetain);
            win.SetIncoming(o2);
            Assert.AreEqual(TransferError.NotAllowed, win.RespondPoach(false));
            long before = me.Team.Funds;
            Assert.AreEqual(TransferError.None, win.RespondPoach(true));
            Assert.IsNotNull(buyer.Find(p.Id));
            Assert.AreEqual(before + 123400, me.Team.Funds, "fee to the seller");
            Assert.AreEqual(80f, w.Market(p).Honor, "honor travels with the player (economy AC2)");
            Assert.AreEqual(2, p.ContractYearsLeft);
        }

        // ------------------------------------------------------------ AC4 target guards

        [Test]
        public void PoachTarget_SellerWithFivePlayersOrSoleMainStarter_IsNotATarget()
        {
            var w = W();
            var win = new TransferWindow(w, 0, -1);
            var c = w.Clubs[2];
            var sole = c.Team.Starters().FirstOrDefault(s => c.Team.LaneOf(s) == s.MainLane && win.SoleMain(c, s));
            if (sole == null)
            {
                sole = AddPlayer(w, c, w.Players.lanes[0].id, 24, 50f);
                foreach (var q in c.Team.Roster.Where(q => q != sole && q.MainLane == sole.MainLane).ToList()) c.Team.RemovePlayer(q);
                c.Team.SetStarter(sole.MainLane, sole);
            }
            while (c.Team.Roster.Count < 7) AddPlayer(w, c, sole.MainLane == "top" ? "mid" : "top", 22, 40f);
            Assert.IsFalse(win.CanBeTarget(c, sole), "a lane's only main-lane starter");
            var st = StarterWithMate(w, c, out _);
            Assert.IsTrue(win.CanBeTarget(c, st));
            while (c.Team.Roster.Count > 5) c.Team.RemovePlayer(c.Team.Roster.Last(q => q != st && c.Team.LaneOf(q) == null));
            Assert.IsFalse(win.CanBeTarget(c, st), "seller with 5 players");
        }

        // ------------------------------------------------------------ AC5 F4 / F3

        [Test]
        public void MaxBid_F4Example_616k_ExitAt590kRaiseAt580k()
        {
            var w = W();
            var win = new TransferWindow(w, 0, -1);
            double max = win.MaxBid(400000, 1f, 0.5f, 0f, 1.0);
            Assert.AreEqual(616000, max, 0.5);
            Assert.AreEqual(29500, win.Step3(590000));
            Assert.AreEqual(29000, win.Step3(580000));
            Assert.AreEqual(15000, win.Step3(300000));
            Assert.AreEqual(5000, win.Step3(60000));
            Assert.IsFalse(win.AiRaises(max, 590000, 10_000_000, 0, 6));
            Assert.IsTrue(win.AiRaises(max, 580000, 10_000_000, 0, 6));
            Assert.IsFalse(win.AiRaises(max, 580000, 600000, 2000, 6), "keeps the 2-segment reserve");
            Assert.IsFalse(win.AiRaises(max, 580000, 10_000_000, 0, 8), "roster would exceed 8");
        }

        // ------------------------------------------------------------ AC6 / AC7 / AC8 / AC9 auction

        private static (LeagueWorld w, TransferWindow win, Club a, Club b) Auction(int player)
        {
            var w = W();
            var win = new TransferWindow(w, 0, player);
            var a = w.Clubs[1]; var b = w.Clubs[2];
            a.Team.ClubPopularity = 90f; b.Team.ClubPopularity = 10f;
            a.Team.Funds = b.Team.Funds = 10_000_000;
            return (w, win, a, b);
        }

        // Every AI club sits at the lot (rev 4); the ones a test does not care about get limit 0 (they leave at once).
        private static void OnlyThese(AuctionLot lot, params Club[] keep)
        {
            foreach (int id in lot.InClubs) if (!keep.Any(k => k.Id == id)) lot.Limits[id] = 0;
        }

        // No AI club can buy on the free market (funds below every floor).
        private static void NoBuyers(LeagueWorld w, Club seller)
        {
            foreach (var c in w.Clubs) if (c != seller) c.Team.Funds = 0;
        }

        [Test]
        public void Auction_TwoAis_HigherLimitWinsBetween286kAnd315k()
        {
            var (w, win, a, b) = Auction(-1);
            var p = w.FreeAgents[0];
            var lot = win.LeagueLot(p, LotKind.Free);
            lot.StartPrice = 200000;
            win.OpenLot(lot);
            Assert.Less(lot.InClubs.IndexOf(a.Id), lot.InClubs.IndexOf(b.Id), "popularity order");
            Assert.AreEqual(w.Clubs.Count, lot.InClubs.Count, "every AI club sits at a league lot");
            OnlyThese(lot, a, b);
            lot.Limits[a.Id] = 400000; lot.Limits[b.Id] = 300000;
            long fundsA = a.Team.Funds;
            Assert.IsTrue(win.RunLot(lot));
            Assert.AreEqual(a.Id, lot.TopBidder);
            Assert.That(lot.Price, Is.InRange(286000L, 315000L));
            Assert.AreEqual(0, lot.Price % 100);
            Assert.IsNotNull(a.Find(p.Id));
            Assert.AreEqual(fundsA - lot.Price, a.Team.Funds, "paid at once; a league lot's money goes to the league");
            Assert.AreEqual(2, p.ContractYearsLeft, "mature free agent: 2 years");
        }

        [Test]
        public void Auction_PlayerAutoBidTo350k_ExitsWhenNextBidAboveLimit_AiWins()
        {
            var (w, win, me, b) = Auction(1);
            var p = w.FreeAgents[0];
            var lot = win.LeagueLot(p, LotKind.Free);
            lot.StartPrice = 200000;
            win.SeatPlayer();
            win.OpenLot(lot);
            OnlyThese(lot, b);
            lot.Limits[b.Id] = 400000;
            win.SetAutoBid(p.Id, 350000);
            Assert.IsTrue(win.RunLot(lot));
            Assert.AreEqual(b.Id, lot.TopBidder);
            Assert.IsTrue(lot.Bidders.Contains(me.Id), "the player bid automatically");
            Assert.Greater(lot.Price + win.Step3(lot.Price), 350000, "the player left because the next bid passed X");
            Assert.LessOrEqual(lot.Price, 400000);
        }

        [Test]
        public void Auction_NobodyBids_UnsoldLotLockedThisWindow_BackInPoolNextYear()
        {
            var (w, win, a, b) = Auction(-1);
            var p = w.FreeAgents[0];
            var lot = win.LeagueLot(p, LotKind.Youth);
            win.OpenLot(lot);
            OnlyThese(lot);
            Assert.IsTrue(win.RunLot(lot));
            Assert.IsFalse(lot.Sold);
            Assert.AreEqual(-1, lot.TopBidder);
            Assert.Contains(p, w.FreeAgents);
            CollectionAssert.DoesNotContain(win.SignablePool(), p, "not in the re-sign list this window");
            var next = new TransferWindow(w, 1, -1);
            CollectionAssert.Contains(next.SignablePool(), p, "back in the pool next year");
        }

        [Test]
        public void Auction_ListedSold_MoneyToSellerContractKept_YouthLotThreeYears()
        {
            var (w, win, a, b) = Auction(-1);
            var seller = w.Clubs[3];
            var q = AddPlayer(w, seller, "mid", 23, 55f, contract: 2, salary: 77000);
            var lot = win.ListedLot(seller, q, false, win.ListedStartPrice(q));
            win.OpenLot(lot);
            OnlyThese(lot, a);
            lot.Limits[a.Id] = 10_000_000;
            long sf = seller.Team.Funds;
            Assert.IsTrue(win.RunLot(lot));
            Assert.AreEqual(a.Id, lot.TopBidder);
            Assert.AreEqual(sf + lot.Price, seller.Team.Funds, "money to the seller");
            Assert.AreEqual(2, q.ContractYearsLeft); Assert.AreEqual(77000, q.Salary);
            Assert.IsNotNull(a.Find(q.Id)); Assert.IsNull(seller.Find(q.Id));
            var y = w.FreeAgents[0];
            var ylot = win.LeagueLot(y, LotKind.Youth);
            win.OpenLot(ylot);
            OnlyThese(ylot, a);
            ylot.Limits[a.Id] = 10_000_000;
            long total = w.Clubs.Sum(c => c.Team.Funds);
            win.RunLot(ylot);
            Assert.AreEqual(3, y.ContractYearsLeft, "youth lot: 3 years");
            Assert.AreEqual(total - ylot.Price, w.Clubs.Sum(c => c.Team.Funds), "league lot money leaves the clubs");
        }

        // ------------------------------------------------------------ AC16 unsold listings: free market, then the league

        private static Club Seller(LeagueWorld w)
        {
            var seller = w.Clubs[3];
            foreach (var p in seller.Team.Roster.Where(p => seller.Team.LaneOf(p) == null).ToList()) { seller.Team.RemovePlayer(p); w.FreeAgents.Add(p); }
            return seller;
        }

        private static AuctionLot RunUnsold(TransferWindow win, AuctionLot lot)
        {
            win.Lots.Add(lot);
            win.OpenLot(lot);
            OnlyThese(lot);
            Assert.IsTrue(win.RunLot(lot));
            Assert.IsFalse(lot.Sold);
            return lot;
        }

        [Test]
        public void Auction_ListedUnsold_NoFreeMarketBuyer_SoldToLeagueAtFireSalePrice_IntoFreePool_WithNews()
        {
            var (w, win, a, b) = Auction(-1);
            var seller = Seller(w);
            var q = AddPlayer(w, seller, "mid", 23, 55f);
            NoBuyers(w, seller);
            long funds = seller.Team.Funds, price = w.Economy.FireSalePrice(q);
            RunUnsold(win, win.ListedLot(seller, q, false, win.ListedStartPrice(q)));
            win.ResolveUnsold();
            Assert.IsNull(seller.Find(q.Id));
            Assert.Contains(q, w.FreeAgents);
            Assert.AreEqual(funds + price, seller.Team.Funds, "value x 0.6");
            Assert.AreEqual(0, q.ContractYearsLeft);
            Assert.IsTrue(win.UnsoldSales.Any(u => u.Player == q && u.Price == price));
            var n = w.News.Last();
            Assert.AreEqual(NewsKind.UnsoldSale, n.Kind); Assert.AreEqual(q.Name, n.PlayerName); Assert.AreEqual(price, n.Amount);
        }

        [Test]
        public void Auction_ListedUnsold_FreeMarketBuyer_SoldAtValue_ContractKept()
        {
            // Arrange: one AI club needs a mid laner and can pay his value
            var (w, win, a, b) = Auction(-1);
            var seller = Seller(w);
            var q = AddPlayer(w, seller, "mid", 23, 55f, contract: 2, salary: 77000);
            NoBuyers(w, seller);
            var buyer = w.Clubs[6];
            foreach (var p in buyer.Team.Roster.Where(p => p.MainLane == "mid" && buyer.Team.LaneOf(p) == null).ToList()) buyer.Team.RemovePlayer(p);
            buyer.Team.Funds = 50_000_000;
            long value = (long)Math.Round(w.Economy.Value(q));
            RunUnsold(win, win.ListedLot(seller, q, false, 10_000_000));
            long sf = seller.Team.Funds;
            // Act
            win.ResolveUnsold();
            // Assert
            Assert.IsNotNull(buyer.Find(q.Id));
            Assert.AreEqual(sf + value, seller.Team.Funds, "the free market pays the value");
            Assert.AreEqual(2, q.ContractYearsLeft); Assert.AreEqual(77000, q.Salary);
            Assert.IsTrue(win.MarketSales.Any(m => m.Player == q && m.BuyerId == buyer.Id && m.AfterAuction));
            Assert.AreEqual(NewsKind.FreeMarketSale, w.News.Last().Kind);
        }

        [Test]
        public void Auction_ListedUnsold_SoldToLeague_NotSignableThisWindow()
        {
            // Arrange
            var (w, win, a, b) = Auction(-1);
            var seller = Seller(w);
            var q = AddPlayer(w, seller, "mid", 23, 55f);
            NoBuyers(w, seller);
            // Act
            RunUnsold(win, win.ListedLot(seller, q, false, win.ListedStartPrice(q)));
            win.ResolveUnsold();
            // Assert: listing then re-signing him free would pocket value x 0.6 for nothing
            Assert.Contains(q, w.FreeAgents);
            Assert.IsFalse(win.SignablePool().Contains(q));
        }

        [Test]
        public void Auction_AiListedUnsold_RosterWouldDropBelow5_Stays()
        {
            var (w, win, a, b) = Auction(-1);
            var seller = Seller(w);
            seller.Team.RemovePlayer(seller.Team.Starters().First(p => p.MainLane != "mid"));
            var q = AddPlayer(w, seller, "mid", 23, 55f);
            NoBuyers(w, seller);
            Assert.AreEqual(5, seller.Team.Roster.Count);
            RunUnsold(win, win.ListedLot(seller, q, false, win.ListedStartPrice(q)));
            win.ResolveUnsold();
            Assert.IsNotNull(seller.Find(q.Id), "roster >= 5 guard");
            Assert.IsTrue(win.UnsoldKept.Any(u => u.Player == q));
            Assert.IsFalse(w.News.Any(x => x.Kind == NewsKind.UnsoldSale));
        }

        [Test]
        public void Auction_AiListedUnsold_LastMainLanePlayer_Stays()
        {
            var (w, win, a, b) = Auction(-1);
            var seller = Seller(w);
            AddPlayer(w, seller, "top", 23, 55f);
            var mid = seller.Team.Roster.Single(p => p.MainLane == "mid");
            NoBuyers(w, seller);
            RunUnsold(win, win.ListedLot(seller, mid, false, win.ListedStartPrice(mid)));
            win.ResolveUnsold();
            Assert.IsNotNull(seller.Find(mid.Id), "last-in-lane guard");
            Assert.IsTrue(win.UnsoldKept.Any(u => u.Player == mid));
        }

        // ------------------------------------------------------------ AC10 / AC11 / AC12 / AC16 player window

        private static (LeagueWorld w, TransferWindow win, Club me) PlayerWindow(long seed = Seed)
        {
            var w = W(seed);
            var me = w.Clubs[0];
            me.Team.Funds = 5_000_000;
            return (w, new TransferWindow(w, 0, me.Id), me);
        }

        private static (LeagueWorld w, TransferWindow win, Club me) Hub(long seed = Seed)
        {
            var (w, win, me) = PlayerWindow(seed);
            win.Continue();
            TransferTestKit.AdvanceTo(win, w, TransferWait.Hub);
            Assert.AreEqual(TransferWait.Hub, win.Waiting);
            return (w, win, me);
        }

        [Test]
        public void Scout_OncePerLane_Age16To19_Minor_HalfSalary_RosterFullRefused()
        {
            // Arrange
            var (w, win, me) = Hub();
            while (me.Team.Roster.Count > 6) me.Team.RemovePlayer(me.Team.Roster.Last(p => me.Team.LaneOf(p) == null));
            long funds = me.Team.Funds;
            // Act
            Assert.AreEqual(TransferError.None, win.Scout("jungle"));
            // Assert
            var s = win.Scouted.Single(x => x.ClubId == me.Id).Player;
            Assert.AreEqual("jungle", s.MainLane); Assert.AreEqual(3, s.ContractYearsLeft);
            Assert.That(s.Age, Is.InRange(16, 19));
            Assert.AreEqual(funds - 50000, me.Team.Funds);
            Assert.AreEqual(TransferError.NotAllowed, win.Scout("jungle"), "once per lane");
            Assert.AreEqual(TransferError.None, win.Scout("mid"), "another lane is allowed");
            Assert.AreEqual(TransferError.RosterFull, win.Scout("top"), "8 players");
            Assert.IsFalse(win.PlayerCanScout("top"));
        }

        [Test]
        public void Minor_CannotStart_DoesNotCountForALane_SalaryHalved()
        {
            // Arrange
            var w = W();
            var c = w.Clubs[0];
            var kid = MakePlayer(w, "mid", 17, 70f);
            var adult = MakePlayer(w, "mid", 18, 70f);
            // Assert
            Assert.IsFalse(c.Team.CanStart(kid));
            Assert.IsTrue(c.Team.CanStart(adult));
            Assert.AreEqual(0.5f, w.Economy.MinorFactor(kid));
            Assert.AreEqual(1f, w.Economy.MinorFactor(adult));
            var full = w.Economy.Breakdown(adult, 1, 1f).Total;
            Assert.AreEqual(full / 2.0, w.Economy.Breakdown(kid, 1, 1f).Total, full * 0.02, "same player data, half salary");
            foreach (var p in c.Team.Roster.Where(p => p.MainLane == "mid").ToList()) c.Team.RemovePlayer(p);
            c.Team.AddPlayer(kid);
            Assert.Throws<InvalidOperationException>(() => c.Team.SetStarter("mid", kid));
            CollectionAssert.Contains(w.MissingLanes(c), "mid", "a minor does not fill a lane");
            w.Ai.PickLineup(c);
            Assert.AreNotEqual(kid, c.Team.GetStarter("mid"));
        }

        [Test]
        public void Hub_PlayerSignedThisYear_CannotBeListedOrSold()
        {
            var (w, win, me) = Hub();
            var q = me.Team.Roster.First(p => me.Team.LaneOf(p) == null);
            w.Market(q).JoinedYear = win.Year;
            Assert.AreEqual(TransferError.NotAllowed, win.ListForAuction(q.Id));
            Assert.AreEqual(TransferError.NotAllowed, win.SellOnFreeMarket(q.Id, out _));
            Assert.IsFalse(win.CanList(me, q, 0), "AI guard too");
        }

        [Test]
        public void Scouting_RatingHiddenInWindow_SalaryIgnoresRating_RenameOnceOnJoining()
        {
            // Arrange
            var (w, win, me) = Hub();
            TransferTestKit.FillRoster(win, w, me);
            while (me.Team.Roster.Count > 6) me.Team.RemovePlayer(me.Team.Roster.Last(p => me.Team.LaneOf(p) == null));
            var veteran = me.Team.Roster[0];
            // Act
            Assert.AreEqual(TransferError.None, win.Scout("mid"));
            var rookie = win.Scouted.Last().Player;
            // Assert
            Assert.IsTrue(win.IsScouted(rookie));
            Assert.IsFalse(win.IsScouted(veteran));
            float t = w.Config.talent.scoutSalary * (float)w.Economy.WageIndex * w.Economy.MinorFactor(rookie);
            Assert.That(rookie.Salary, Is.InRange(t * 0.9f - 1f, t * 1.1f + 1f), "the salary does not depend on the rating");
            Assert.IsFalse(win.CanRename(veteran), "only rookies");
            Assert.AreEqual(TransferError.NotAllowed, win.RenameRookie(veteran.Id, "测试新名"));
            Assert.AreEqual(TransferError.Unknown, win.RenameRookie(rookie.Id, veteran.Name), "taken name: he keeps his one rename");
            Assert.IsTrue(win.CanRename(rookie));
            Assert.AreEqual(TransferError.None, win.RenameRookie(rookie.Id, "测试新名"));
            Assert.AreEqual("测试新名", rookie.Name);
            Assert.AreEqual(TransferError.NotAllowed, win.RenameRookie(rookie.Id, "阿强"), "once");
            Assert.AreEqual("测试新名", rookie.Name);
        }

        [Test]
        public void Hub_OffLaneFillIn_ReturnsToBench_WhenMainLanePlayerArrives()
        {
            // Arrange: playtest 2026-11-05 -- the mid lane emptied, a bench player stands in while the hub signs someone else
            var (w, win, me) = Hub();
            TransferTestKit.FillRoster(win, w, me);
            foreach (var p in me.Team.Roster.Where(p => p.MainLane == "mid").ToList()) me.Team.RemovePlayer(p);
            while (me.Team.Roster.Count > 6) me.Team.RemovePlayer(me.Team.Roster.Last(p => p.MainLane != "mid" && me.Team.LaneOf(p) == null));
            var other = win.SignablePool().First(p => me.Team.CanStart(p) && p.MainLane != "mid");
            Assert.AreEqual(TransferError.None, win.SignFree(other.Id));
            Assert.AreNotEqual("mid", me.Team.GetStarter("mid")?.MainLane, "fixture: an off-lane bench player fills the empty lane");
            // Act
            var mid = win.SignablePool().First(p => p.MainLane == "mid" && me.Team.CanStart(p));
            Assert.AreEqual(TransferError.None, win.SignFree(mid.Id));
            // Assert
            Assert.AreEqual(mid.Id, me.Team.GetStarter("mid")?.Id, "the new mid laner takes his own lane");
            foreach (var lane in w.Players.lanes) Assert.AreEqual(lane.id, me.Team.GetStarter(lane.id)?.MainLane, lane.id + " is played by a main-lane player");
        }

        [Test]
        public void Hub_ListThreeIncludingOnlyMid_ThenSignTwo_FinishAllowed()
        {
            // Arrange: AC10 -- sell 3 (one is the only mid laner), buy 2, the roster is checked only at the finish
            var (w, win, me) = Hub();
            TransferTestKit.FillRoster(win, w, me);
            while (me.Team.Roster.Count < 7) AddPlayer(w, me, "support", 25, 40f);
            foreach (var p in me.Team.Roster.Where(p => p.MainLane == "mid").ToList()) me.Team.RemovePlayer(p);
            var mid = AddPlayer(w, me, "mid", 25, 60f);
            var others = me.Team.Roster.Where(p => p != mid && me.Team.LaneOf(p) == null && w.Market(p).JoinedYear != win.Year).Take(2).ToList();
            Assert.AreEqual(2, others.Count);
            // Act + Assert
            Assert.AreEqual(TransferError.None, win.ListForAuction(mid.Id));
            foreach (var p in others) Assert.AreEqual(TransferError.None, win.ListForAuction(p.Id));
            Assert.AreEqual(me.Team.Roster.Count - 3, win.EffectiveRoster(me));
            CollectionAssert.Contains(win.PlayerMissingLanes(), "mid");
            Assert.AreEqual(TransferError.IncompleteRoster, win.Finish(), "a lane without an adult main-lane player");
            var newMid = win.SignablePool().First(p => p.MainLane == "mid" && me.Team.CanStart(p));
            Assert.AreEqual(TransferError.None, win.SignFree(newMid.Id));
            var any = win.SignablePool().First(p => me.Team.CanStart(p));
            Assert.AreEqual(TransferError.None, win.SignFree(any.Id));
            Assert.AreEqual(TransferError.None, win.CanFinish());
            Assert.AreEqual(TransferError.None, win.Finish());
            Assert.AreEqual(TransferWait.AuctionReview, win.Waiting, "auto auction at the finish, then its results page (AC19)");
            Assert.IsFalse(win.PlayerSeated, "the player does not bid in the auto auction");
            Assert.AreEqual(TransferError.None, win.ConfirmAuction());
            Assert.AreEqual(TransferStep.Done, win.Step);
            Assert.IsTrue(win.Lots.Where(l => l.SellerId == me.Id).All(l => l.Finished));
            Assert.IsNull(me.Find(mid.Id), "a listed player always leaves (sold, free market or league)");
        }

        [Test]
        public void Hub_RosterEight_BuyAndScoutRefused_ListedCountAsGone()
        {
            var (w, win, me) = Hub();
            TransferTestKit.FillRoster(win, w, me);
            while (me.Team.Roster.Count < 8) AddPlayer(w, me, "support", 25, 40f);
            var free = win.SignablePool().First();
            Assert.AreEqual(TransferError.RosterFull, win.SignFree(free.Id));
            Assert.AreEqual(TransferError.RosterFull, win.Scout("mid"));
            var bench = me.Team.Roster.First(p => me.Team.LaneOf(p) == null && w.Market(p).JoinedYear != win.Year);
            Assert.AreEqual(TransferError.None, win.ListForAuction(bench.Id));
            Assert.AreEqual(TransferError.None, win.SignFree(free.Id), "the listed player counts as gone");
        }

        [Test]
        public void Hub_FinishWithFourPlayersOrEmptyLane_Refused()
        {
            var (w, win, me) = Hub();
            string lane = "adc";
            foreach (var p in me.Team.Roster.Where(p => p.MainLane == lane).ToList()) me.Team.RemovePlayer(p);
            while (me.Team.Roster.Count < 6) AddPlayer(w, me, "top", 22, 40f);
            CollectionAssert.Contains(win.PlayerMissingLanes(), lane);
            Assert.AreEqual(TransferError.IncompleteRoster, win.Finish());
            while (me.Team.Roster.Count > 4) me.Team.RemovePlayer(me.Team.Roster.Last());
            Assert.AreEqual(TransferError.IncompleteRoster, win.Finish());
            TransferTestKit.FillRoster(win, w, me);
            Assert.AreEqual(TransferError.None, win.Finish());
            Assert.AreEqual(TransferStep.Done, win.Step);
        }

        [Test]
        public void Hub_FreeMarketSale_BuyerPaysValueAtOnce_NoBuyer_ThenLeagueOption()
        {
            // Arrange
            var (w, win, me) = Hub();
            TransferTestKit.FillRoster(win, w, me);
            var q = AddPlayer(w, me, "mid", 24, 60f, contract: 2, salary: 80000);
            NoBuyers(w, me);
            // Act: nobody can pay
            Assert.AreEqual(TransferError.NoBuyer, win.SellOnFreeMarket(q.Id, out int none));
            Assert.AreEqual(-1, none);
            Assert.IsTrue(win.NoBuyerFound(q));
            // a club that needs a mid laner gets money
            var buyer = w.Clubs[6];
            foreach (var p in buyer.Team.Roster.Where(p => p.MainLane == "mid" && buyer.Team.LaneOf(p) == null).ToList()) buyer.Team.RemovePlayer(p);
            buyer.Team.Funds = 50_000_000;
            long funds = me.Team.Funds, value = (long)Math.Round(w.Economy.Value(q));
            Assert.AreEqual(TransferError.None, win.SellOnFreeMarket(q.Id, out int b));
            // Assert
            Assert.AreEqual(buyer.Id, b);
            Assert.AreEqual(funds + value, me.Team.Funds, "money at once");
            Assert.IsNotNull(buyer.Find(q.Id));
            Assert.AreEqual(80000, q.Salary);
        }

        [Test]
        public void Hub_SellToLeague_OnlyAfterNoBuyer_LockedThisWindow()
        {
            var (w, win, me) = Hub();
            TransferTestKit.FillRoster(win, w, me);
            var q = AddPlayer(w, me, "mid", 24, 60f);
            Assert.AreEqual(TransferError.NotAllowed, win.SellToLeague(q.Id), "try the free market first");
            NoBuyers(w, me);
            win.SellOnFreeMarket(q.Id, out _);
            long funds = me.Team.Funds, price = w.Economy.FireSalePrice(q);
            Assert.AreEqual(TransferError.None, win.SellToLeague(q.Id));
            Assert.AreEqual(funds + price, me.Team.Funds);
            Assert.Contains(q, w.FreeAgents);
            Assert.IsFalse(win.SignablePool().Contains(q));
        }

        [Test]
        public void Hub_AuctionEnteredOnce_ReserveIsStartPrice_NoListingAfterwards()
        {
            var (w, win, me) = Hub();
            TransferTestKit.FillRoster(win, w, me);
            var q = AddPlayer(w, me, "mid", 24, 60f);
            Assert.AreEqual(TransferError.None, win.ListForAuction(q.Id, 123456));
            Assert.AreEqual(123500, win.Lots.Single(l => l.Player == q).StartPrice, "reserve rounded to 100 = start price");
            Assert.AreEqual(TransferError.None, win.SetReserve(q.Id, 50_000_000));
            Assert.IsTrue(win.Lots.Where(l => l.SellerId < 0).All(l => win.SignablePool().All(p => p != l.Player)), "league lots cannot be signed before the auction");
            Assert.AreEqual(TransferError.None, win.EnterAuction());
            for (int g = 0; g < 50 && win.Waiting == TransferWait.AuctionBid; g++) { win.BidExit(); win.Continue(); }
            Assert.AreEqual(TransferWait.AuctionReview, win.Waiting);
            Assert.AreEqual(TransferError.None, win.ConfirmAuction());
            Assert.AreEqual(TransferWait.Hub, win.Waiting, "back to the hub");
            Assert.IsTrue(win.AuctionDone);
            Assert.IsNull(me.Find(q.Id), "nobody pays a 50M reserve: free market or league");
            var r = me.Team.Roster.First(p => w.Market(p).JoinedYear != win.Year && me.Team.LaneOf(p) == null);
            Assert.AreEqual(TransferError.AuctionDone, win.EnterAuction());
            Assert.AreEqual(TransferError.AuctionDone, win.ListForAuction(r.Id));
        }

        [Test]
        public void Hub_PoachAnyNumber_AiAnswersAtOnce_OneOfferPerPlayer()
        {
            var (w, win, me) = Hub();
            me.Team.Funds = 100_000_000;
            while (me.Team.Roster.Count > 5) me.Team.RemovePlayer(me.Team.Roster.Last(p => me.Team.LaneOf(p) == null));
            foreach (var c in w.Clubs.Where(c => c != me).Take(4))
            {
                var st = c.Team.Starters().First(p => c.Team.LaneOf(p) == p.MainLane && w.Market(p).OfferedYear != win.Year);
                if (c.Team.Roster.Count >= 8) c.Team.RemovePlayer(c.Team.Roster.Last(p => c.Team.LaneOf(p) == null));
                AddPlayer(w, c, st.MainLane, 22, 40f); // a same-lane mate: the starter is no longer his lane's only main-lane player
                while (c.Team.Roster.Count < 6) AddPlayer(w, c, st.MainLane, 22, 40f);
            }
            var targets = win.PlayerPoachTargets();
            Assert.GreaterOrEqual(targets.Count, 3);
            int made = 0;
            foreach (var t in targets.Take(3))
            {
                var o = win.Poach(t.Player.Id, out var e);
                Assert.AreEqual(TransferError.None, e);
                Assert.IsNotNull(o.Accepted, "answered at once");
                made++;
                if (o.Accepted == true) { me.Team.RemovePlayer(t.Player); continue; } // he moved: keep room for the next offer
                Assert.IsNull(win.Poach(t.Player.Id, out e));
                Assert.AreEqual(TransferError.NotAllowed, e, "a retained player cannot be asked again this year");
            }
            Assert.AreEqual(3, made, "more than the old limit of 2");
        }

        [Test]
        public void Rollover_NoRenegotiation_UnderpaidAndUnhappy_WantsTransfer()
        {
            // Arrange
            var (w, win, me) = PlayerWindow();
            var sad = AddPlayer(w, me, "mid", 22, 70f, contract: 3, salary: 1000);
            var ok = AddPlayer(w, me, "top", 22, 70f, contract: 3, salary: 1000);
            sad.Mood = 10f; ok.Mood = 80f;
            // Act
            win.Continue();
            TransferTestKit.AdvanceTo(win, w, TransferWait.Hub);
            // Assert
            Assert.AreEqual(1000, sad.Salary, "no in-contract raise");
            Assert.IsTrue(w.Market(sad).WantsTransfer);
            Assert.IsFalse(w.Market(ok).WantsTransfer, "happy enough");
        }

        // ------------------------------------------------------------ talent.md rev 4 retirement requests

        [Test]
        public void Retirement_32Forced_30And31Ask_29Never()
        {
            var w = W();
            Assert.AreEqual(RetireRequest.Forced, w.Talent.RetireRequestOf(MakePlayer(w, "mid", 32, 60f), () => 0.99));
            var p31 = MakePlayer(w, "mid", 31, 60f);
            var p30 = MakePlayer(w, "mid", 30, 60f, contract: 3);
            Assert.AreEqual(RetireRequest.Asks, w.Talent.RetireRequestOf(p31, () => 0.49));
            Assert.AreEqual(RetireRequest.None, w.Talent.RetireRequestOf(p31, () => 0.51));
            Assert.AreEqual(RetireRequest.Asks, w.Talent.RetireRequestOf(p30, () => 0.0), "whatever the contract");
            Assert.AreEqual(RetireRequest.None, w.Talent.RetireRequestOf(MakePlayer(w, "mid", 29, 60f), () => 0.0));
        }

        private static (LeagueWorld w, TransferWindow win, Club me, Player old) Veteran(long seed = Seed)
        {
            var (w, win, me) = PlayerWindow(seed);
            Player old = null;
            for (int i = 0; i < 40 && old == null; i++)
            {
                var p = AddPlayer(w, me, "support", 31, 60f);
                long id = p.Id;
                if (w.Keys.U01("retire", win.Year, id) < w.Config.talent.retireSignedChance) old = p; else me.Team.RemovePlayer(p);
            }
            win.Continue();
            Assert.AreEqual(TransferWait.Retirement, win.Waiting);
            foreach (var r in win.Retirements.Where(r => r.ClubId == me.Id && r.Player != old && r.Answer == null).ToList()) win.AnswerRetirement(r.Player.Id, RetireAnswer.Retain);
            return (w, win, me, old);
        }

        [Test]
        public void Retirement_Agree_LeavesAtRollover_WithNews()
        {
            var (w, win, me, old) = Veteran();
            Assert.AreEqual(TransferError.None, win.AnswerRetirement(old.Id, RetireAnswer.Agree));
            win.Continue();
            Assert.IsNull(me.Find(old.Id));
            Assert.Contains(old, win.Retired);
            Assert.IsTrue(w.News.Any(n => n.Kind == NewsKind.Retirement && n.PlayerName == old.Name));
        }

        [Test]
        public void Retirement_Retain_MoodMinus15_StressGainTimes1_3()
        {
            var (w, win, me, old) = Veteran();
            float mood = old.Mood, gain = old.StressGainMultiplier;
            Assert.AreEqual(TransferError.None, win.AnswerRetirement(old.Id, RetireAnswer.Retain));
            Assert.AreEqual(Math.Max(0f, mood - 15f), old.Mood, 1e-4f);
            Assert.AreEqual(gain * 1.3f, old.StressGainMultiplier, 1e-4f);
            win.Continue();
            Assert.IsNotNull(me.Find(old.Id), "stays");
        }

        [Test]
        public void Retirement_Sell_ListedWhenTheHubOpens()
        {
            var (w, win, me, old) = Veteran();
            Assert.AreEqual(TransferError.None, win.AnswerRetirement(old.Id, RetireAnswer.Sell));
            TransferTestKit.AdvanceTo(win, w, TransferWait.Hub);
            var lot = win.Lots.SingleOrDefault(l => l.Player == old);
            Assert.IsNotNull(lot);
            Assert.IsTrue(lot.Retiree);
            Assert.AreEqual(me.Id, lot.SellerId);
            Assert.AreEqual(TransferError.None, win.Unlist(old.Id), "the player may withdraw him");
        }

        [Test]
        public void AgeDiscount_And_HonorInValue_F4Examples()
        {
            var w = W();
            var e = w.Economy;
            Assert.AreEqual(1.0, e.AgeDiscount(29)); Assert.AreEqual(0.85, e.AgeDiscount(30), 1e-6);
            Assert.AreEqual(0.7, e.AgeDiscount(31), 1e-6); Assert.AreEqual(0.4, e.AgeDiscount(33), 1e-6); Assert.AreEqual(0.4, e.AgeDiscount(36), 1e-6);
            var old = MakePlayer(w, "mid", 31, 80f, potential: 80f);
            e.HonorOf = p => p == old ? 100f : 0f;
            // WS (80x2 + 80x0.8 + 8x0.3) / 3.1 = 73.03 -> 120 wan x 0.7303^4 = 34.14 wan x 1.3 x 0.7 = 31.07 wan (economy.md F4 example 3)
            Assert.AreEqual(310660, e.Value(old), 100);
        }

        // ------------------------------------------------------------ league.md AI 转会期

        [Test]
        public void AiPickLineup_FullRosterWithOnlyMinorsInALane_ReleasesOneAndStartsAnAdult()
        {
            // 12-yr sim 2026-11-16 seed 1009 crashed: a full AI roster whose support players were all minors had no support starter
            var w = W();
            var c = w.Clubs[3];
            // one adult per other lane (no off-lane adult to fill in), the rest support minors up to max_roster
            var keep = c.Team.Roster.Where(p => p.MainLane != "support").GroupBy(p => p.MainLane).Select(g => g.First()).ToList();
            foreach (var p in c.Team.Roster.Where(p => !keep.Contains(p)).ToList()) c.Team.RemovePlayer(p);
            while (c.Team.Roster.Count < w.Config.ai.maxRoster) AddPlayer(w, c, "support", 16, 45f);
            w.Ai.PickLineup(c);
            var st = c.Team.Starters().FirstOrDefault(p => c.Team.LaneOf(p) == "support");
            Assert.IsNotNull(st);
            Assert.IsTrue(c.Team.CanStart(st), "an adult starts in support");
            Assert.LessOrEqual(c.Team.Roster.Count, w.Config.ai.maxRoster);
        }

        [Test]
        public void AiRetireAnswer_SoleAdultMainRetain_ValuableSell_ElseAgree()
        {
            var w = W();
            var win = new TransferWindow(w, 0, -1);
            var c = w.Clubs[4];
            while (c.Team.Roster.Count < 7) AddPlayer(w, c, "support", 22, 40f);
            var sole = c.Team.Roster.FirstOrDefault(p => win.SoleAdultMain(c, p)) ?? c.Team.Roster.First(p => p.MainLane != "support");
            foreach (var q in c.Team.Roster.Where(q => q != sole && q.MainLane == sole.MainLane).ToList()) c.Team.RemovePlayer(q);
            Assert.AreEqual(RetireAnswer.Retain, win.AiRetireAnswer(c, sole));
            var rich = AddPlayer(w, c, "support", 30, 80f);
            Assert.GreaterOrEqual(w.Economy.Value(rich), 100000);
            Assert.AreEqual(RetireAnswer.Sell, win.AiRetireAnswer(c, rich));
            var poor = MakePlayer(w, "support", 31, 20f, potential: 40f);
            c.Team.AddPlayer(poor);
            Assert.Less(w.Economy.Value(poor), 100000);
            Assert.AreEqual(RetireAnswer.Agree, win.AiRetireAnswer(c, poor));
        }

        [Test]
        public void AiListings_DebtSellsTopPaidStarter_FloorSellsTwoBench()
        {
            var w = W();
            var win = new TransferWindow(w, 0, -1);
            var c = w.Clubs[4];
            while (c.Team.Roster.Count < 7) AddPlayer(w, c, "support", 22, 40f, salary: 30000);
            long bill = TransferWindow.WageBill(c);
            c.Debt = (long)(0.3 * bill);
            win.AiListings(c);
            var listable = c.Team.Starters().Where(p => win.CanList(c, p, 0)).OrderByDescending(p => p.Salary).First();
            Assert.AreEqual(listable, win.Lots.Single(l => l.SellerId == c.Id).Player);
            win.Lots.Clear();
            c.Debt = 0;
            c.Team.Funds = (long)w.Ai.Floor(c) - 1;
            win.AiListings(c);
            var mine = win.Lots.Where(l => l.SellerId == c.Id).ToList();
            Assert.AreEqual(2, mine.Count);
            Assert.IsTrue(mine.All(l => c.Team.LaneOf(l.Player) == null));
        }

        [Test]
        public void AiScoutLane_RosterAndFloor_MissingLaneFirst()
        {
            var w = W();
            var win = new TransferWindow(w, 0, -1);
            var c = w.Clubs[4];
            while (c.Team.Roster.Count < 7) AddPlayer(w, c, "support", 22, 40f);
            c.Team.Funds = (long)w.Ai.Floor(c) + 100000;
            Assert.AreEqual(w.WeakestLane(c), win.AiScoutLane(c));
            c.Team.Funds = (long)w.Ai.Floor(c) + 10000;
            Assert.IsNull(win.AiScoutLane(c), "funds - 5 wan < floor");
            c.Team.Funds = 50_000_000;
            AddPlayer(w, c, "support", 22, 40f);
            Assert.IsNull(win.AiScoutLane(c), "roster 8");
            foreach (var p in c.Team.Roster.Where(p => p.MainLane == "mid").ToList()) c.Team.RemovePlayer(p);
            Assert.AreEqual("mid", win.AiScoutLane(c));
        }

        // ------------------------------------------------------------ AC17 poaching

        [Test]
        public void AiPoach_TargetsTheChampionsBestStarter_AtMostTwoOffersPerClub()
        {
            var w = W();
            var win = new TransferWindow(w, 0, -1);
            var buyer = w.Clubs[0];
            buyer.Team.Funds = 50_000_000;
            foreach (var c in w.Clubs) c.LastYearFinalsPlace = 0;
            var champ = w.Clubs[5];
            champ.LastYearFinalsPlace = 1;
            StarterWithMate(w, champ, out _);
            string wl = w.WeakestLane(buyer);
            var expected = champ.Team.Starters().Where(p => win.CanBeTarget(champ, p)).OrderByDescending(p => win.PoachScore(buyer, p, wl)).First();
            var t = win.AiPoachTarget(buyer, out var seller, out long fee);
            Assert.AreEqual(champ, seller);
            Assert.AreEqual(expected, t);
            Assert.LessOrEqual(fee, buyer.Team.Funds - w.Ai.Floor(buyer));
            Assert.That(fee, Is.InRange(w.Economy.Value(t) * 1.0 - 1, w.Economy.Value(t) * 1.3 + 1));
            // whole all-AI window: <= 2 offers per buyer, one offer per player
            var w2 = W(Seed + 1);
            foreach (var c in w2.Clubs) c.Team.Funds += 3_000_000;
            var win2 = new TransferWindow(w2, 0, -1);
            win2.Continue();
            Assert.AreEqual(TransferStep.Done, win2.Step);
            Assert.Greater(win2.Offers.Count, 0);
            foreach (var g in win2.Offers.GroupBy(o => o.BuyerId)) Assert.LessOrEqual(g.Count(), 2);
            Assert.AreEqual(win2.Offers.Count, win2.Offers.Select(o => o.Player.Id).Distinct().Count());
            Assert.IsTrue(win2.Offers.All(o => o.Round == 1 || o.Round == 2));
            Assert.LessOrEqual(win2.Scouted.Count, w2.Clubs.Count, "AI scouts at most once a window");
        }

        // ------------------------------------------------------------ whole window, integration, determinism (AC14)

        [Test]
        public void AllAiWindow_EveryClubEndsWithFiveToEightAndAllLanes_PoolCapped()
        {
            var w = W();
            var win = new TransferWindow(w, 0, -1);
            win.Continue();
            Assert.AreEqual(TransferStep.Done, win.Step);
            foreach (var c in w.Clubs)
            {
                Assert.That(c.Team.Roster.Count, Is.InRange(5, 8), c.Name);
                Assert.IsEmpty(w.MissingLanes(c), c.Name);
                Assert.AreEqual(5, c.Team.Starters().Count);
            }
            Assert.LessOrEqual(w.FreeAgents.Count(p => w.Market(p).LockedYear != 0), 35, "talent AC8: cap at the end, unsold lots excluded");
            Assert.AreEqual(8, win.NewPlayers.Count(p => w.Market(p).YouthYear == 0), "8 youth a year");
            Assert.That(win.Lots.Count(l => l.SellerId < 0), Is.EqualTo(3), "2 youth + 1 free agent");
        }

        private static string RunSession(int seed, out GameSession s)
        {
            s = MakeSession(seed);
            for (int i = 0; i < 12; i++)
            {
                s.ApplyScriptedPlan();
                s.Resolve();
                if (s.EventPhase != EventPhase.None) s.Season.AutoPlay();
                if (i < 11) s.BeginNext();
            }
            Assert.IsTrue(s.InTransferWindow, "the finals open the window for the player");
            var win = s.Window;
            var me = s.PlayerClub;
            // the player's decisions (fixed script): retain retirees, renew 2 years, one poach offer, auction with auto-bid, then finish
            for (int guard = 0; guard < 400 && s.InTransferWindow; guard++)
            {
                switch (win.Waiting)
                {
                    case TransferWait.Retirement:
                        foreach (var r in win.Retirements.Where(r => r.ClubId == me.Id && r.Answer == null).ToList()) win.AnswerRetirement(r.Player.Id, RetireAnswer.Retain);
                        break;
                    case TransferWait.Renewal:
                        foreach (var r in win.Renewals.Where(r => r.ClubId == me.Id && r.Years == null).ToList()) win.Renew(r.Player.Id, 2);
                        break;
                    case TransferWait.PoachResponse: win.RespondPoach(true); break;
                    case TransferWait.Hub:
                        if (!win.AuctionDone)
                        {
                            var t = win.PlayerPoachTargets().FirstOrDefault();
                            if (t != null) win.Poach(t.Player.Id, out _);
                            win.EnterAuction();
                            continue;
                        }
                        TransferTestKit.FillRoster(win, s.World, me);
                        win.Finish();
                        continue;
                    case TransferWait.AuctionBid: win.BidAuto(win.CurrentLot.StartPrice * 2); break;
                    case TransferWait.AuctionReview: win.ConfirmAuction(); continue;
                }
                if (s.InTransferWindow) win.Continue();
            }
            return s.World.StateHash();
        }

        [Test]
        public void Integration_WarmUpYear1WindowYear2_PlayerDecidesThroughTheApi_SameSeedSameHash()
        {
            string h1 = RunSession(Seed, out var s);
            Assert.IsFalse(s.InTransferWindow);
            Assert.AreEqual(2, s.Season.Year);
            var last = s.World.LastWindow;
            Assert.IsNotNull(last);
            Assert.AreEqual(TransferStep.Done, last.Step);
            Assert.IsTrue(last.AuctionDone);
            Assert.IsTrue(last.PlayerSeated, "the player entered the auction");
            Assert.That(s.Team.Roster.Count, Is.InRange(5, 8));
            Assert.IsEmpty(s.World.MissingLanes(s.PlayerClub));
            Assert.AreEqual(s.World.WageIndex, last.WageIndexAfter);
            Assert.That(s.World.WageIndex, Is.InRange(0.8, 1.3));
            s.BeginNext();
            Assert.AreEqual(0, s.Season.SegmentIndexInYear, "year 2 starts at segment 1");
            s.ApplyScriptedPlan();
            s.Resolve();
            string h2 = RunSession(Seed, out _);
            Assert.AreEqual(h1, h2, "AC14: same seed + same decisions -> same window");
            Assert.AreNotEqual(h1, RunSession(Seed + 3, out _));
        }

        [Test]
        public void Performance_TransferWindow_AllAi_Under5ms()
        {
            new TransferWindow(W(1), 0, -1).Continue(); // JIT
            var times = new List<double>();
            for (int i = 0; i < 5; i++)
            {
                var w = W(200 + i);
                var sw = Stopwatch.StartNew();
                new TransferWindow(w, 0, -1).Continue();
                sw.Stop();
                times.Add(sw.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            TestContext.WriteLine("window ms: " + string.Join(", ", times.Select(t => t.ToString("F2"))));
            Assert.LessOrEqual(times[2], 5.0);
        }
    }
}
