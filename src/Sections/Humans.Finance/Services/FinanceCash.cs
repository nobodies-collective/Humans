using Humans.Base.Extensions;
using Humans.Finance.Contracts;
using Humans.Finance.Models;
using Humans.Holded.Contracts;
using NodaTime;

namespace Humans.Finance.Services;

/// <summary><paramref name="Lines"/> are the feed's unreconciled lines as <see cref="SupplierRecon.BankLines"/>
/// classes them. <paramref name="Unread"/> says why there is no feed at all, <paramref name="SplitUnread"/> why the
/// lines cannot be told apart. <paramref name="CampLines"/> maps a feed line id to the camp order whose unbooked bank
/// payment names it, <paramref name="ReviewLines"/> to the order whose half-booked invoice does.
/// <paramref name="StoreLines"/> is every line any Store payment names. <paramref name="Payouts"/> shows what a
/// half-way booking already posted. <paramref name="Balance"/> is the bank's own, as
/// <see cref="FinanceCash.BankBalance"/> gives it.</summary>
internal sealed record FinanceBankSources(
    IReadOnlyList<SupplierBankLine> Lines,
    IReadOnlyList<SepaPayoutTransferRow> Transfers,
    IReadOnlyList<PleoTopUpRow> TopUps,
    IReadOnlyDictionary<string, Guid> CampLines,
    string? Unread = null,
    string? SplitUnread = null,
    IReadOnlyDictionary<string, Guid>? ReviewLines = null,
    IReadOnlySet<string>? StoreLines = null,
    FinancePayoutLedger? Payouts = null,
    decimal? Balance = null);

/// <summary>Ledger lines of the bank account and of the open transfers' creditor accounts.</summary>
internal sealed record FinancePayoutLedger(IReadOnlyList<HoldedLedgerLineInfo> Lines, DateTimeZone Zone);

/// <summary>What the cash table is built from. <paramref name="BankAccount"/> is the ledger account Holded's bank
/// feed is mirrored for, null when none is configured. <paramref name="Reserves"/> is Stripe's held reserve by ledger
/// account, with a key for every account linked to Stripe; <paramref name="CampCards"/> the unbooked card money of each camp order, which sits on
/// <paramref name="StoreAccount"/>. <paramref name="CardsInReview"/> are the orders whose card money Store cannot
/// tell: it stays unexplained.</summary>
internal sealed record FinanceCashSources(
    FinanceLedgerCardsVm Ledger,
    int? BankAccount,
    FinanceBankSources? Bank,
    IReadOnlyList<PleoSpendRow> PleoSpend,
    IReadOnlyList<PleoTopUpRow> PleoTopUps,
    IReadOnlyDictionary<int, decimal> Reserves,
    int? StoreAccount,
    IReadOnlyList<(Guid OrderId, decimal Amount)> CampCards,
    IReadOnlyList<Guid>? CardsInReview = null);

/// <summary>
/// The one definition of Overview's cash table and To do's Book section. Pure, so a test seeds it directly. Every
/// amount is from the association's side: plus is money in.
/// </summary>
internal static class FinanceCash
{
    internal static FinanceCashTable Build(FinanceCashSources s) => new([.. s.Ledger.CashAccounts.Select(a =>
        a.AccountNum == s.BankAccount && s.Bank is { } bank ? BankRow(a, bank)
        : a.AccountNum == PleoBooking.PleoTreasury ? PleoRow(a, s)
        : a.Source is not null && s.Reserves.ContainsKey(a.AccountNum) ? StripeRow(a, s)
        : Row(a, FinanceCashKind.Uncompared, a.Amount, []))]);

    /// <summary><paramref name="really"/> null is unread; the items are still what Humans can name.</summary>
    private static FinanceCashRow Row(
        FinanceAccountLineVm a, FinanceCashKind kind, decimal? really, IReadOnlyList<FinanceStillToBook> items,
        string? unknown = null)
    {
        var still = items.Sum(i => i.Amount);
        return new(a.AccountNum, a.Name, kind, a.Amount, still, really - a.Amount - still, really, items, unknown);
    }

    private static FinanceCashRow Unread(FinanceAccountLineVm a, FinanceCashKind kind, string why) =>
        new(a.AccountNum, a.Name, kind, a.Amount, null, null, null, [], why);

    private static FinanceCashRow PleoRow(FinanceAccountLineVm a, FinanceCashSources s)
    {
        if (a.Source?.Balance is not { } wallet)
            return Unread(a, FinanceCashKind.Pleo, a.Source?.Unknown ?? "Pleo has not been swept yet.");
        return Row(a, FinanceCashKind.Pleo, wallet,
        [
            .. s.PleoSpend.Where(r => r.State != PleoSpendState.Booked).Select(r => new FinanceStillToBook(
                FinanceTodoKind.CardSpend, a.AccountNum, r.Amount, r.Entry.Id, r.State == PleoSpendState.Ready)),
            .. s.PleoTopUps.Where(t => t.HoldedEntry is null).Select(t => new FinanceStillToBook(
                FinanceTodoKind.CardTopUps, a.AccountNum, t.Amount, t.PleoId)),
        ]);
    }

    private static FinanceCashRow StripeRow(FinanceAccountLineVm a, FinanceCashSources s)
    {
        if (a.Source!.Balance is not { } balance)
            return Unread(a, FinanceCashKind.Stripe, a.Source.Unknown ?? "Stripe's balance is unknown.");
        var items = new List<FinanceStillToBook>();
        if (a.AccountNum == s.StoreAccount)
            items.AddRange(s.CampCards.Where(c => c.Amount != 0m).Select(c => new FinanceStillToBook(
                FinanceTodoKind.CampPayments, a.AccountNum, c.Amount, c.OrderId.ToString())));
        // Stripe holds the reserve out of its balance, Holded still counts it.
        if (s.Reserves.GetValueOrDefault(a.AccountNum) is var reserve && reserve != 0m)
            items.Add(new FinanceStillToBook(FinanceTodoKind.StripeReserve, a.AccountNum, -reserve));
        var row = Row(a, FinanceCashKind.Stripe, balance, items);
        return a.AccountNum == s.StoreAccount ? row with { InReview = s.CardsInReview } : row;
    }

    /// <summary>The bank's own balance after the newest line of its feed, when it can be set against the ledger.
    /// Null when it cannot be told, and while the ledger mirror may be behind or ahead of it: not read at all, a line
    /// of its read day or later already tied in Holded, or a bank-account entry dated after the newest line.</summary>
    internal static decimal? BankBalance(
        IReadOnlyList<HoldedBankMovementDto> feed, IReadOnlyList<HoldedLedgerLineInfo> bankLedger,
        LocalDate? ledgerRead, DateTimeZone zone)
    {
        if (feed.Count == 0 || ledgerRead is not { } read) return null;
        var newest = feed.Max(m => m.Date);
        if (feed.Any(m => m.Date >= read && !string.Equals(m.Status, "pending", StringComparison.Ordinal))
            || bankLedger.Any(l => l.Date.InZone(zone).Date > newest))
            return null;
        return ChainEnd([.. feed.Where(m => m.Date == newest)]);
    }

    /// <summary>A day's lines carry no time, but each starts from its balance less its amount. Null unless they
    /// form one chain with one end: a balance is missing, a line is, or the day ends where it began.</summary>
    private static decimal? ChainEnd(IReadOnlyList<HoldedBankMovementDto> day)
    {
        if (day.Any(m => m.Balance is null)) return null;
        var steps = day.Select(m => (From: m.Balance!.Value - m.Amount, To: m.Balance!.Value)).ToList();
        var net = steps.Select(s => (At: s.To, By: 1)).Concat(steps.Select(s => (At: s.From, By: -1)))
            .GroupBy(x => x.At)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.By));
        var open = net.Where(n => n.Value != 0).ToList();
        // A lone line of nothing starts and ends on one balance.
        if (open.Count == 0) return net.Count == 1 ? net.Keys.Single() : null;
        if (open.Count != 2 || open.Any(n => Math.Abs(n.Value) != 1)) return null;

        var end = open.Single(n => n.Value == 1).Key;
        var reached = new HashSet<decimal> { end };
        for (var left = steps; left.Count > 0;)
        {
            var next = left.Where(s => !reached.Contains(s.From) && !reached.Contains(s.To)).ToList();
            // Lines that touch nothing reached are a second chain.
            if (next.Count == left.Count) return null;
            foreach (var s in left.Except(next))
                reached.UnionWith([s.From, s.To]);
            left = next;
        }
        return end;
    }

    /// <summary>Really there is the bank's own balance, else the ledger plus every unreconciled line's money the ledger
    /// does not hold; what the balance holds beyond that is the remainder. Each line
    /// goes to the first queue that claims it: payout transfer, top-up, camp transfer, bill. Store naming the line
    /// beats a bill that only matches its amount.</summary>
    private static FinanceCashRow BankRow(FinanceAccountLineVm a, FinanceBankSources bank)
    {
        if (bank.Unread is { } why) return Unread(a, FinanceCashKind.Bank, why);

        var live = bank.Transfers.Where(t => !t.IsWithdrawn).ToList();
        var bookedTopUps = bank.TopUps.Where(t => t.HoldedEntry is not null).Select(t => t.PleoId)
            .ToHashSet(StringComparer.Ordinal);
        var lines = bank.Lines.OrderBy(l => l.Date).ThenBy(l => l.MovementId, StringComparer.Ordinal).ToList();
        var payout = lines.ToDictionary(l => l.MovementId,
            l => live.Where(t => !t.IsBooked && Pays(t, l.MovementId)).ToList(), StringComparer.Ordinal);
        bool IsCamps(string id) => bank.CampLines.ContainsKey(id) || bank.ReviewLines?.ContainsKey(id) == true
            || bank.StoreLines?.Contains(id) == true;
        // A bill two lines could each have paid is nobody's to say.
        var claims = lines
            .Where(l => l.Kind == SupplierBankLineKind.Outgoing && payout[l.MovementId].Count == 0
                        && !IsCamps(l.MovementId))
            .SelectMany(l => l.Candidates.Select(d => d.Id))
            .GroupBy(id => id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        var really = a.Amount;
        var items = new List<FinanceStillToBook>();
        var unexplained = new List<FinanceUnexplainedLine>();
        void Unexplained(SupplierBankLine line) => unexplained.Add(new(line.MovementId, line.Date));
        var inReview = new List<Guid>();
        var maybe = new List<FinanceMaybePaidLine>();
        void Maybe(SupplierBankLine line) =>
            maybe.AddRange(line.Candidates.Select(d => new FinanceMaybePaidLine(d.Id, line.Date)));
        string? halfSettled = null;
        foreach (var line in lines)
        {
            // Booked transfers on this line are in the ledger and only wait for Holded's reconcile.
            var settled = live.Where(t => t.IsBooked
                && string.Equals(t.HoldedBankMovementId, line.MovementId, StringComparison.Ordinal)).ToList();
            var booked = settled.Sum(t => -t.Amount);
            var left = line.Amount - booked;
            // Somebody settled part of it in Holded: that part is in the ledger. A line mirrored before the
            // reconciled part was kept cannot say how much.
            if (settled.Count == 0 && string.Equals(line.Status, "partial", StringComparison.Ordinal))
            {
                if (line.Reconciled is not null)
                    left = line.Left;
                else
                {
                    halfSettled ??= $"the bank line of {line.Date.ToDate()} for {line.Amount.ToEuro()} is partly reconciled in Holded, and how much of it is left is not known";
                    Maybe(line);
                    continue;
                }
            }
            var open = payout[line.MovementId];

            if (open.Count > 0)
            {
                var due = open.Select(t => (t.TransferId,
                    Posted: Posted(bank.Payouts, a.AccountNum, t, line.Date), t.Amount)).ToList();
                if (due.Exists(d => d.Posted is null))
                {
                    halfSettled ??= $"Holded's payments of {line.Date.ToDate()} on a creditor account do not match what Humans recorded for a payout booking that stopped half-way";
                    continue;
                }
                // A part reconciled in Holded is already off what is left, the posted money with it.
                if (settled.Count > 0 || !string.Equals(line.Status, "partial", StringComparison.Ordinal))
                    left += due.Sum(d => d.Posted!.Value);
                really += left;
                items.AddRange(due.Select(d => new FinanceStillToBook(
                    FinanceTodoKind.PayoutsPaid, a.AccountNum, d.Posted!.Value - d.Amount, d.TransferId.ToString())));
                if (left + due.Sum(d => d.Amount - d.Posted!.Value) != 0m) Unexplained(line);
                continue;
            }
            if (left == 0m) continue;
            if (line.Kind == SupplierBankLineKind.PleoTopUp)
            {
                if (line.TopUpId is { } load && bookedTopUps.Contains(load)) continue;
                items.Add(new FinanceStillToBook(FinanceTodoKind.CardTopUps, a.AccountNum, left, line.MovementId));
            }
            else if (bank.CampLines.TryGetValue(line.MovementId, out var order))
                items.Add(new FinanceStillToBook(FinanceTodoKind.CampPayments, a.AccountNum, left, order.ToString()));
            else if (bank.ReviewLines?.TryGetValue(line.MovementId, out var stuck) == true)
            {
                Unexplained(line);
                inReview.Add(stuck);
            }
            // Store's, but nothing of its order waits to be booked as a whole: a transfer and its refund.
            else if (bank.StoreLines?.Contains(line.MovementId) == true)
                Unexplained(line);
            else if (booked == 0m && line.Kind == SupplierBankLineKind.Outgoing
                     && line.Candidates is [var bill] && !bill.IsProforma && claims[bill.Id] == 1)
                items.Add(new FinanceStillToBook(
                    FinanceTodoKind.SupplierBillsPaid, a.AccountNum, left, bill.Id, Date: line.Date));
            else
            {
                Unexplained(line);
                Maybe(line);
            }
            really += left;
        }

        var stated = bank.Balance ?? really;
        var row = Row(a, FinanceCashKind.Bank, stated, items) with
        {
            Remainder = stated - really,
            Lines = unexplained,
            InReview = [.. inReview.Distinct()],
            MaybePaid = [.. maybe.Select(m => m.DocId).Distinct(StringComparer.Ordinal)],
            MaybeLines = maybe,
        };
        if (halfSettled is not null)
            return row with
            {
                StillToBook = null,
                Unexplained = null,
                Really = null,
                Unknown = halfSettled,
                Lines = null,
                Remainder = 0m,
            };
        // The balance is known, what part of the gap is still to book is not. The items Humans can name stay.
        return bank.SplitUnread is not { } split ? row
            : row with { StillToBook = null, Unexplained = null, Unknown = split, Lines = null, Remainder = 0m };
    }

    /// <summary>What a booking that stopped half-way already took off the bank account in the ledger. Its journal
    /// entry carries the transfer's id; Holded drops that tag on a document payment, so those are the creditor's
    /// payments on the line's day. Null when those are not as many as the payment ids saved: how much is this
    /// transfer's cannot be told.</summary>
    private static decimal? Posted(
        FinancePayoutLedger? ledger, int bankAccount, SepaPayoutTransferRow t, LocalDate lineDate)
    {
        if (ledger is null) return 0m;
        var tag = t.TransferId.ToString("N");
        var creditor = ledger.Lines.Where(l => l.AccountNum == t.SupplierAccountNum).ToList();
        var onDay = t.PostedButNotBooked
            ? creditor.Where(l => string.Equals(l.Type, "payment", StringComparison.Ordinal)
                                  && l.Date.InZone(ledger.Zone).Date == lineDate).ToList()
            : [];
        if (t.PostedButNotBooked && onDay.Count != Service.SplitRefs(t.HoldedPaymentRefs).Count) return null;
        var entries = creditor.Where(l => l.Description?.Contains(tag, StringComparison.Ordinal) == true)
            .Concat(onDay)
            .Select(l => l.EntryKey())
            .ToHashSet(StringComparer.Ordinal);
        var posted = ledger.Lines.Where(l => l.AccountNum == bankAccount && entries.Contains(l.EntryKey()))
            .Sum(l => l.Credit - l.Debit);
        return Math.Clamp(posted, 0m, t.Amount);
    }

    private static bool Pays(SepaPayoutTransferRow t, string movementId) =>
        string.Equals(t.CandidateBankMovementId, movementId, StringComparison.Ordinal)
        || string.Equals(t.BatchLine?.MovementId, movementId, StringComparison.Ordinal);

}
