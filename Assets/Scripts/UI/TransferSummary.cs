using System.Collections.Generic;
using EsportsManager.Leagues;
using EsportsManager.Session;

namespace EsportsManager.UI
{
    /// <summary>
    /// Text of the transfer window's player-club decisions: open requests of a retirement / renewal wait, and the auction results
    /// page (buys, sales, free-market sales after the auction, league sales). Reads <see cref="TransferWindow"/> only.
    /// </summary>
    public static class TransferSummary
    {
        /// <summary>True while the player club still has an unanswered request in a retirement / renewal wait.</summary>
        public static bool HasOpen(TransferWindow win, TransferWait w)
        {
            if (w == TransferWait.Retirement) { foreach (var r in win.Retirements) if (r.ClubId == win.PlayerClubId && r.Answer == null) return true; }
            else if (w == TransferWait.Renewal) { foreach (var r in win.Renewals) if (r.ClubId == win.PlayerClubId && r.Years == null) return true; }
            return false;
        }

        /// <summary>The auction result lines of the player club (empty = nothing happened to it).</summary>
        public static List<string> Lines(GameSession s, TransferWindow win)
        {
            var lines = new List<string>();
            int me = win.PlayerClubId;
            foreach (var l in win.Lots)
            {
                if (l.Sold && l.TopBidder == me) lines.Add(string.Format(UiStrings.StepBoughtFormat, l.Player.Name, UiKit.N0(l.Price)));
                else if (l.Sold && l.SellerId == me) lines.Add(string.Format(UiStrings.StepSoldFormat, l.Player.Name, s.World.Clubs[l.TopBidder].Name, UiKit.N0(l.Price)));
            }
            foreach (var m in win.MarketSales)
            {
                if (!m.AfterAuction || m.SellerId != me) continue;
                lines.Add(m.BuyerId >= 0 ? string.Format(UiStrings.StepFreeMarketFormat, m.Player.Name, s.World.Clubs[m.BuyerId].Name, UiKit.N0(m.Price))
                    : string.Format(UiStrings.StepUnsoldSaleFormat, m.Player.Name, UiKit.N0(m.Price)));
            }
            foreach (var u in win.UnsoldKept) if (u.ClubId == me) lines.Add(string.Format(UiStrings.StepUnsoldKeptFormat, u.Player.Name));
            return lines;
        }
    }
}
