using System;
using System.Collections.Generic;
using EsportsManager.Events;
using EsportsManager.Session;

namespace EsportsManager.UI
{
    /// <summary>Kind of a bill line.</summary>
    public enum BillLineKind
    {
        /// <summary>Income (positive amount).</summary>
        Income,
        /// <summary>Expense (positive amount, shown with a minus).</summary>
        Expense,
    }

    /// <summary>One line of the segment bill.</summary>
    public sealed class BillLine
    {
        /// <summary>Income or expense.</summary>
        public BillLineKind Kind;
        /// <summary>Label, e.g. "直播".</summary>
        public string Label;
        /// <summary>Who caused it (player names) or a count, may be empty.</summary>
        public string Who = "";
        /// <summary>Small note under the line (event effects), may be empty.</summary>
        public string Note = "";
        /// <summary>Amount in yuan, &gt;= 0 (the kind gives the sign).</summary>
        public long Amount;
    }

    /// <summary>The bill of one resolved segment: lines, totals and remarks. Built by <see cref="SummaryBill.Build"/>.</summary>
    public sealed class SegmentBill
    {
        /// <summary>Income lines then expense lines, in display order.</summary>
        public List<BillLine> Lines = new List<BillLine>();
        /// <summary>Sum of the income lines.</summary>
        public long IncomeTotal;
        /// <summary>Sum of the expense lines.</summary>
        public long ExpenseTotal;
        /// <summary>Funds after - funds before (= IncomeTotal - ExpenseTotal, see <see cref="SummaryBill.Build"/>).</summary>
        public long Net;
        /// <summary>Funds before / after.</summary>
        public long FundsBefore, FundsAfter;
        /// <summary>Remarks below the totals (sponsorship attempts, new contracts, declined offers, media).</summary>
        public List<string> Remarks = new List<string>();
    }

    /// <summary>
    /// Segment settlement as a bill (2026-11-19 user decision): every money line of the summary with who caused it, the club
    /// events with their own lines, totals and the funds change. Pure mapping of <see cref="SegmentResult"/>; unit-tested. If the
    /// lines do not add up to the actual funds change (money booked outside the summary), an "其他" line takes the difference, so
    /// the bill always balances.
    /// </summary>
    public static class SummaryBill
    {
        /// <summary>Builds the bill. <paramref name="eventText"/> resolves a text key with names filled.</summary>
        public static SegmentBill Build(SegmentResult r, Func<long, string> name, Func<EventOccurrence, string, string> eventText, int rosterCount)
        {
            var sum = r.Summary;
            var b = new SegmentBill { FundsBefore = r.FundsBefore, FundsAfter = r.FundsAfter, Net = r.FundsAfter - r.FundsBefore };

            var streamers = new List<string>();
            foreach (var p in sum.Players) if (p.LivestreamIncome > 0) streamers.Add(name(p.PlayerId));
            var dealers = new List<string>();
            foreach (var o in sum.OffersAccepted) { string n = name(o.PlayerId); if (!dealers.Contains(n)) dealers.Add(n); }

            Add(b, BillLineKind.Income, UiStrings.LivestreamIncome, Names(streamers), sum.LivestreamIncome, true);
            Add(b, BillLineKind.Income, UiStrings.BusinessIncome, Names(dealers), sum.BusinessIncome, true);
            Add(b, BillLineKind.Income, UiStrings.SponsorIncome, "", sum.SponsorshipIncome, true);
            Add(b, BillLineKind.Income, UiStrings.PrizeMoney, "", sum.PrizeMoney, false);
            Add(b, BillLineKind.Income, UiStrings.BillMedia, "", sum.MediaIncome, false);
            foreach (var e in sum.Events)
                if (e.FundsDelta > 0) Add(b, BillLineKind.Income, eventText(e, e.TitleKey), Who(e, name), e.FundsDelta, false, Note(e));

            Add(b, BillLineKind.Expense, UiStrings.BillSalary, string.Format(UiStrings.BillPeopleFormat, rosterCount), sum.Report.SalaryShare, true);
            foreach (var e in sum.Events)
                if (e.FundsDelta < 0) Add(b, BillLineKind.Expense, eventText(e, e.TitleKey), Who(e, name), -e.FundsDelta, false, Note(e));

            long counted = b.IncomeTotal - b.ExpenseTotal;
            long rest = b.Net - counted;
            if (rest > 0) Add(b, BillLineKind.Income, UiStrings.BillOther, "", rest, false);
            else if (rest < 0) Add(b, BillLineKind.Expense, UiStrings.BillOther, "", -rest, false);

            for (int i = 0; i < sum.SponsorAttempts.Count; i++)
            {
                var a = sum.SponsorAttempts[i];
                b.Remarks.Add(a.Voided ? string.Format(UiStrings.SponsorVoidedFormat, i + 1)
                    : string.Format(UiStrings.SponsorAttemptFormat, i + 1, UiKit.Pct(a.Chance), a.Success ? UiStrings.Success : UiStrings.Failure));
            }
            foreach (var c in sum.NewContracts)
                b.Remarks.Add(string.Format(UiStrings.NewContractFormat, UiKit.Yuan(c.AmountPerSegment), c.SegmentsRemaining));
            foreach (var o in sum.OffersDeclined)
                b.Remarks.Add(string.Format(UiStrings.OfferDeclinedFormat, name(o.PlayerId), UiKit.Yuan(o.Amount)));
            foreach (var o in sum.OffersVoided)
                b.Remarks.Add(string.Format(UiStrings.OfferVoidedFormat, name(o.PlayerId), UiKit.Yuan(o.Amount)));
            if (sum.MediaAccepted + sum.MediaDeclined > 0)
                b.Remarks.Add(string.Format(UiStrings.BillMediaRemarkFormat, sum.MediaAccepted, sum.MediaDeclined));
            return b;
        }

        private static void Add(SegmentBill b, BillLineKind kind, string label, string who, long amount, bool always, string note = "")
        {
            if (amount == 0 && !always) return;
            b.Lines.Add(new BillLine { Kind = kind, Label = label, Who = who ?? "", Amount = amount, Note = note ?? "" });
            if (kind == BillLineKind.Income) b.IncomeTotal += amount; else b.ExpenseTotal += amount;
        }

        private static string Names(List<string> names) => string.Join(UiStrings.NameSeparator, names);

        private static string Who(EventOccurrence e, Func<long, string> name)
        {
            if (!e.PlayerId.HasValue) return "";
            string a = name(e.PlayerId.Value);
            if (!e.PartnerId.HasValue) return a;
            return a + UiStrings.NameSeparator + (e.PartnerName ?? name(e.PartnerId.Value));
        }

        // The event's non-money effects in one line (the money is the line's amount).
        private static string Note(EventOccurrence e)
        {
            var parts = new List<string>();
            foreach (var x in e.Effects)
                if (x.Type != EffectType.Funds) parts.Add(EventEffectText.Describe(x, true, e.PartnerId.HasValue).Text);
            return string.Join(UiStrings.EffJoin, parts);
        }
    }
}
