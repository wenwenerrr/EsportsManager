using EsportsManager.Leagues;

namespace EsportsManager.UI
{
    /// <summary>Tabs of the transfer hub's channel panel (transfer.md rev 4 转会桌).</summary>
    public enum HubTab
    {
        /// <summary>Poach AI starters.</summary>
        Poach = 0,
        /// <summary>Free market: sign free agents.</summary>
        FreeMarket = 1,
        /// <summary>National scouting, once per lane.</summary>
        Scout = 2,
        /// <summary>The auction: lots and the entry.</summary>
        Auction = 3,
    }

    /// <summary>
    /// Story 005 / rev 4: the transfer-window flow of the UI controller. After the finals' "继续" the window screen replaces Main;
    /// every click forwards to <see cref="TransferWindow"/> and then lets the window run on (<see cref="TransferWindow.Continue"/>)
    /// to the next decision. When the player finishes the hub the window closes, the next year opens and Main returns with a
    /// banner. No rules here.
    /// </summary>
    public sealed partial class GameUi
    {
        /// <summary>Text of the auto-bid limit field (yuan).</summary>
        public string AutoBidText;
        /// <summary>Selected channel tab of the hub.</summary>
        public HubTab HubTab { get; private set; } = HubTab.FreeMarket;
        /// <summary>Text of the reserve / rename fields per player id (typed but not applied yet).</summary>
        public System.Collections.Generic.Dictionary<long, string> FieldText { get; } = new System.Collections.Generic.Dictionary<long, string>();
        /// <summary>True while the transfer screen is shown.</summary>
        public bool TransferOpen => Stack.Contains(ScreenId.Transfer);

        private TransferWindow Win => Session.Window;

        private UiScreen TransferUiScreen() => new UiScreen(ScreenId.Transfer, false, r => TransferScreen.Build(this, r));

        /// <summary>Shows the transfer window screen.</summary>
        public void ShowTransfer()
        {
            MarkScreenChange();
            Stack.Reset(TransferUiScreen());
            Message = UiStrings.Hint; MessageIsError = false;
            Refresh();
        }

        private void After(TransferError e, bool continueWindow = true)
        {
            if (e != TransferError.None) { Say(UiStrings.XferError(e), true); return; }
            if (continueWindow && Win != null) Win.Continue();
            if (!Session.InTransferWindow) { EnterNewYear(); return; }
            Message = UiStrings.Hint; MessageIsError = false;
            Refresh();
        }

        private void Done(string message)
        {
            if (!Session.InTransferWindow) { EnterNewYear(); return; }
            Message = message; MessageIsError = false;
            Refresh();
        }

        private void EnterNewYear()
        {
            if (!Session.TryBeginNext(out var be)) { Stack.Reset(MainUiScreen()); Say(ErrorText(be), true); return; }
            MarkScreenChange();
            Stack.Reset(MainUiScreen());
            PushStartPopups();
            Banner = string.Format(UiStrings.NewYearFormat, Session.Season?.Year ?? 1);
            Message = UiStrings.Hint; MessageIsError = false;
            Refresh();
        }

        /// <summary>"下一步": runs the window on (refused while the current list is not fully answered).</summary>
        public void TransferNext()
        {
            if (Win == null) return;
            var w = Win.Waiting;
            if ((w == TransferWait.Retirement || w == TransferWait.Renewal) && TransferSummary.HasOpen(Win, w)) { Say(UiStrings.XferUnanswered, true); return; }
            if (w == TransferWait.AuctionReview) { After(Win.ConfirmAuction(), false); return; }
            Win.Continue();
            After(TransferError.None, false);
        }

        /// <summary>Answers a retirement request.</summary>
        public void AnswerRetirement(long id, RetireAnswer a) => After(Win?.AnswerRetirement(id, a) ?? TransferError.WrongStep, false);
        /// <summary>Renews an expired contract.</summary>
        public void Renew(long id, int years) => After(Win?.Renew(id, years) ?? TransferError.WrongStep, false);
        /// <summary>Lets an expired player go.</summary>
        public void ReleasePlayer(long id) => After(Win?.Release(id) ?? TransferError.WrongStep, false);
        /// <summary>Accepts (true) or retains (false) on the incoming offer.</summary>
        public void RespondPoach(bool accept) => After(Win?.RespondPoach(accept) ?? TransferError.WrongStep);

        // ---- hub

        /// <summary>Switches the hub's channel tab.</summary>
        public void SetHubTab(HubTab t) { HubTab = t; Refresh(); }

        /// <summary>Lists a player for the auction (reserve from the field when typed, else the default).</summary>
        public void ListForAuction(long id)
        {
            long? reserve = FieldText.TryGetValue(id, out var t) && long.TryParse(t, out long x) && x > 0 ? x : (long?)null;
            After(Win?.ListForAuction(id, reserve) ?? TransferError.WrongStep, false);
        }
        /// <summary>Applies the typed reserve to a listing.</summary>
        public void SetReserve(long id)
        {
            if (!FieldText.TryGetValue(id, out var t) || !long.TryParse(t, out long x) || x <= 0) { Say(UiStrings.XferError(TransferError.Unknown), true); return; }
            After(Win?.SetReserve(id, x) ?? TransferError.WrongStep, false);
        }
        /// <summary>Withdraws a listing.</summary>
        public void Unlist(long id) => After(Win?.Unlist(id) ?? TransferError.WrongStep, false);
        /// <summary>Puts a player on the free market (sold at once when an AI club wants him).</summary>
        public void SellOnFreeMarket(long id)
        {
            if (Win == null) return;
            var p = Session.PlayerClub.Find(id);
            var e = Win.SellOnFreeMarket(id, out int buyer);
            if (e == TransferError.NoBuyer) { Say(string.Format(UiStrings.HubNoBuyerFormat, p?.Name), true); return; }
            if (e != TransferError.None) { Say(UiStrings.XferError(e), true); return; }
            Done(string.Format(UiStrings.HubSoldFormat, p?.Name, Session.World.Clubs[buyer].Name, UiKit.N0((long)Session.World.Economy.Value(p))));
        }
        /// <summary>Sells a player nobody wanted to the league (x 0.6).</summary>
        public void SellToLeague(long id) => After(Win?.SellToLeague(id) ?? TransferError.WrongStep, false);
        /// <summary>Makes a poach offer (the AI answers at once).</summary>
        public void Poach(long id)
        {
            if (Win == null) return;
            var o = Win.Poach(id, out var e);
            if (o == null) { Say(UiStrings.XferError(e), true); return; }
            Done(string.Format(o.Accepted == true ? UiStrings.HubPoachDoneFormat : UiStrings.HubPoachRetainedFormat, o.Player.Name, Session.World.Clubs[o.SellerId].Name, UiKit.N0(o.Fee)));
        }
        /// <summary>Signs a free agent (2 years).</summary>
        public void SignFree(long id) => After(Win?.SignFree(id) ?? TransferError.WrongStep, false);
        /// <summary>Scouts a lane.</summary>
        public void Scout(string lane) => After(Win?.Scout(lane) ?? TransferError.WrongStep, false);
        /// <summary>Enters the auction (once per window).</summary>
        public void EnterAuction() => After(Win?.EnterAuction() ?? TransferError.WrongStep, false);
        /// <summary>Gives a joining rookie his one new name (the typed one).</summary>
        public void RenamePlayer(long id)
        {
            var p = Session.PlayerClub?.Find(id);
            if (Win == null || p == null || !FieldText.TryGetValue(-id, out var t) || Win.RenameRookie(id, t) != TransferError.None) { Say(UiStrings.RenameRefused, true); return; }
            FieldText.Remove(-id);
            Done(string.Format(UiStrings.RenamedFormat, p.Name));
        }
        /// <summary>"完成转会".</summary>
        public void FinishWindow()
        {
            if (Win == null) return;
            var e = Win.Waiting != TransferWait.Hub ? TransferError.WrongStep : Win.CanFinish();
            if (e != TransferError.None) { Say(UiStrings.XferError(e), true); return; }
            After(Win.Finish(), false);
        }

        // ---- auction

        /// <summary>Raises once on the running lot.</summary>
        public void BidRaise() => After(Win?.BidRaise() ?? TransferError.WrongStep);
        /// <summary>Leaves the running lot.</summary>
        public void BidExit() => After(Win?.BidExit() ?? TransferError.WrongStep);
        /// <summary>Auto-bids up to the limit typed in the field (yuan).</summary>
        public void BidAuto()
        {
            if (!long.TryParse(AutoBidText, out long x) || x <= 0) { Say(UiStrings.XferError(TransferError.Unknown), true); return; }
            After(Win?.BidAuto(x) ?? TransferError.WrongStep);
        }
    }
}
