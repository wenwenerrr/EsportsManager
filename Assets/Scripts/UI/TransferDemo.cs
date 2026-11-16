using System;
using System.Collections.Generic;
using System.Linq;
using EsportsManager.Leagues;
using EsportsManager.Players;
using EsportsManager.Session;
using UnityEngine;

namespace EsportsManager.UI
{
    /// <summary>
    /// Story 005 / rev 4 debug demos (screenshots only, never normal play): play year 1 with the scripted plan, walk the finals
    /// through the UI into the transfer window, then answer with defaults until the requested step. DEBUG set-ups make sure the
    /// step has something to show for the fixed seed: two veterans (one at the mandatory age), two contracts ending, the AI clubs
    /// given money (an incoming poach offer), one listing in the hub, one lane emptied (empty-lane highlight).
    /// </summary>
    public static class TransferDemo
    {
        /// <summary>Runs the demo set-up and leaves the UI on the requested step.</summary>
        public static void Run(GameUi ui, GameSession s, DemoState demo)
        {
            for (int i = 0; i < s.SegmentsPerYear - 1; i++) { s.ApplyScriptedPlan(); s.ResolveAndAdvance(); }
            var me = s.PlayerClub;
            var w = s.World;
            if (demo == DemoState.XferRetire)
            {
                var bench = me.Team.Roster.Where(p => me.Team.LaneOf(p) == null).Take(2).ToList();
                int[] ages = { 32, 31 };
                for (int k = 0; k < bench.Count; k++) while (bench[k].Age < ages[k]) bench[k].AdvanceYear();
            }
            if (demo == DemoState.XferRenew)
                foreach (var p in me.Team.Roster.Take(2)) p.ContractYearsLeft = 1;
            if (demo == DemoState.XferOffer)
            {
                foreach (var c in w.Clubs) if (c != me) c.Team.Funds += 20_000_000;
                foreach (var st in me.Team.Starters().Take(2))
                {
                    var mate = w.BestFree(new[] { st.MainLane });
                    if (mate != null && me.Team.Roster.Count < 8) w.Sign(me, mate, 2);
                }
            }
            if (demo == DemoState.XferPoach) me.Team.Funds += 2_000_000;
            if ((demo == DemoState.XferAuction || demo == DemoState.XferHub || demo == DemoState.XferPoach) && me.Team.Roster.Count >= 7)
                foreach (var p in me.Team.Roster.Where(p => me.Team.LaneOf(p) == null).OrderBy(p => p.GetLaneScore(p.MainLane)).Take(me.Team.Roster.Count - 6).ToList())
                { me.Team.RemovePlayer(p); w.FreeAgents.Add(p); }
            s.ApplyScriptedPlan();
            ui.Resolve();
            ui.NextSegment();
            ui.StartEventStage();
            ui.ContinueAfterEvent();
            var win = s.Window;
            if (win == null) { Debug.LogWarning("TransferDemo: the window did not open."); return; }
            var target = demo == DemoState.XferRetire ? TransferWait.Retirement : demo == DemoState.XferRenew ? TransferWait.Renewal
                : demo == DemoState.XferOffer ? TransferWait.PoachResponse : demo == DemoState.XferAuction ? TransferWait.AuctionBid : TransferWait.Hub;
            for (int guard = 0; guard < 300 && s.InTransferWindow; guard++)
            {
                // the offer demo shows an offer that can still be retained (skips offers to players retained before)
                if (win.Waiting == target && !(target == TransferWait.PoachResponse && !win.PendingIncoming.CanRetain)) break;
                switch (win.Waiting)
                {
                    case TransferWait.Retirement:
                        foreach (var r in win.Retirements.Where(r => r.ClubId == me.Id && r.Answer == null).ToList()) win.AnswerRetirement(r.Player.Id, RetireAnswer.Retain);
                        break;
                    case TransferWait.Renewal:
                        foreach (var r in win.Renewals.Where(r => r.ClubId == me.Id && r.Years == null).ToList()) win.Renew(r.Player.Id, 2);
                        break;
                    case TransferWait.PoachResponse: win.RespondPoach(!win.PendingIncoming.CanRetain); break;
                    case TransferWait.Hub:
                        if (demo == DemoState.XferAuction)
                        {
                            var sell = me.Team.Roster.FirstOrDefault(p => me.Team.LaneOf(p) == null && w.Market(p).JoinedYear != win.Year);
                            if (sell != null) win.ListForAuction(sell.Id);
                            win.EnterAuction();
                        }
                        break;
                    case TransferWait.AuctionBid: win.BidExit(); break;
                    case TransferWait.AuctionReview: win.ConfirmAuction(); break;
                }
                win.Continue();
            }
            if (win.Waiting != target) Debug.LogWarning("TransferDemo: step " + target + " was not reached (now " + win.Waiting + ").");
            if (demo == DemoState.XferHub && win.Waiting == TransferWait.Hub)
            {
                var sell = me.Team.Roster.FirstOrDefault(p => me.Team.LaneOf(p) != null && w.Market(p).JoinedYear != win.Year);
                if (sell != null) win.ListForAuction(sell.Id);
                win.Scout(w.Players.lanes[0].id);
                ui.SetHubTab(HubTab.Auction);
            }
            if (demo == DemoState.XferPoach) ui.SetHubTab(HubTab.Poach);
            if (demo == DemoState.XferResign && s.InTransferWindow)
            {
                string lane = w.Players.lanes[3].id;
                foreach (var p in me.Team.Roster.Where(p => p.MainLane == lane).ToList()) { me.Team.RemovePlayer(p); w.FreeAgents.Add(p); }
                ui.SetHubTab(HubTab.FreeMarket);
            }
            if (demo == DemoState.XferAuction && win.CurrentLot != null) ui.AutoBidText = ((long)w.Economy.Value(win.CurrentLot.Player)).ToString();
            ui.ShowTransfer();
        }

        /// <summary>Media demo (economy.md 媒体邀约): the open segment gets two invitations and the media pop-up opens.</summary>
        public static void Media(GameUi ui, GameSession s)
        {
            var c = s.PlayerClub;
            c.Runner.MediaInvitations.Clear();
            for (int i = 1; i <= 2; i++) c.Runner.MediaInvitations.Add(new Segments.MediaInvitation { Id = i, Income = s.World.MediaIncome(c.Team.ClubPopularity) });
            ui.ClosePopups();
            ui.OpenMedia();
        }

        /// <summary>
        /// Fire-sale demo (DEBUG set-up): the player club's funds are pushed below 0 before the segment resolves through the UI, so
        /// the self-rescue sells the weakest bench player; the settlement shows the notice pop-up.
        /// </summary>
        public static void FireSale(GameUi ui, GameSession s)
        {
            var c = s.PlayerClub;
            var w = s.World;
            while (c.Team.Roster.Count < 7) { var p = w.BestFree(null); if (p == null) break; w.Sign(c, p, 2); }
            c.Team.Funds = -60_000;
            s.ApplyScriptedPlan();
            foreach (var o in s.UnansweredOffers()) s.DeclineOffer(o.Id);
            ui.Resolve();
        }

        /// <summary>
        /// Crisis demo (DEBUG set-up): five players, a deficit, good mood, saved business earnings: the first check starts the crisis,
        /// the second rolls chip-ins (seed search over a few segments); the main screen shows the banner and the notice pop-up.
        /// </summary>
        public static void Crisis(GameUi ui, GameSession s)
        {
            var c = s.PlayerClub;
            var w = s.World;
            foreach (var p in new List<Player>(c.Team.Roster)) if (c.Team.LaneOf(p) == null) { c.Team.RemovePlayer(p); w.FreeAgents.Add(p); }
            for (int seg = 0; seg < 6; seg++)
            {
                foreach (var p in c.Team.Roster) { p.Mood = 90f; p.PersonalBusinessEarnings = 40_000; }
                c.Team.Funds = Math.Min(c.Team.Funds, -150_000);
                var st = c.Team.Starters();
                for (int i = 0; i < st.Count; i++) for (int j = i + 1; j < st.Count; j++) c.Team.SetFamiliarity(st[i].Id, st[j].Id, 100f);
                w.Notices.Clear();
                s.ApplyScriptedPlan();
                s.ResolveAndAdvance();
                if (w.Notices.Exists(n => n.Kind == NoticeKind.ChipIn) && c.InCrisis) break;
            }
            ui.ShowMainForDemo();
        }

        /// <summary>Fired demo (DEBUG set-up): a deficit through the whole grace period; the 被解雇 screen with the new offers.</summary>
        public static void Fired(GameUi ui, GameSession s)
        {
            var c = s.PlayerClub;
            var w = s.World;
            foreach (var p in new List<Player>(c.Team.Roster)) if (c.Team.LaneOf(p) == null) { c.Team.RemovePlayer(p); w.FreeAgents.Add(p); }
            for (int seg = 0; seg < 4 && !s.Dismissed; seg++)
            {
                foreach (var p in c.Team.Roster) p.PersonalBusinessEarnings = 0;
                c.Team.Funds = Math.Min(c.Team.Funds, -300_000);
                s.ApplyScriptedPlan();
                foreach (var o in s.UnansweredOffers()) s.DeclineOffer(o.Id);
                if (seg < 3 && !s.Dismissed) { s.Resolve(); if (s.EventPhase != EventPhase.None) s.Season.AutoPlay(); if (!s.Dismissed) s.BeginNext(); }
            }
            if (!s.Dismissed) Debug.LogWarning("TransferDemo: the manager was not fired.");
            ui.ShowFired();
            ui.SelectOffer(0);
        }

    }
}
