using AwesomeAssertions;
using Humans.Finance.Contracts;
using Humans.Finance.Models;
using Humans.Finance.Services;
using Humans.Holded.Contracts;
using Humans.Pleo.Contracts;
using NodaTime;
using Xunit;

namespace Humans.Finance.Tests;

public class FinanceCashTests
{
    private const int Bank = 57200001;
    private const int Savings = 57200002;
    private const int Pleo = 57200003;
    private const int StoreStripe = 44100003;
    private static readonly LocalDate Day = new(2026, 11, 14);
    private static readonly Guid Order = Guid.NewGuid();

    private static SupplierDocVm Bill(string id, decimal pending) =>
        new(id, "F-" + id, "Supplier " + id, "c" + id, new LocalDate(2026, 3, 1), pending, pending, true, false, null,
            "https://app.holded.com/" + id);

    private static SupplierBankLine Line(
        string id, decimal amount, SupplierBankLineKind? kind = null, params SupplierDocVm[] bills) =>
        new(id, Day, amount, id, "pending",
            kind ?? (amount < 0m ? SupplierBankLineKind.Outgoing : SupplierBankLineKind.Incoming), bills);

    private static SepaPayoutTransferRow Transfer(
        decimal amount, string? candidate = null, Instant? booked = null, string? bookedOn = null) =>
        new(Guid.NewGuid(), Guid.NewGuid(), "f.xml", Instant.FromUtc(2026, 11, 1, 9, 0), Guid.NewGuid(), Guid.NewGuid(),
            40000002, null, "Ana", "ES**1234", amount, booked, null, bookedOn, null, null, null, candidate);

    private static PleoSpendRow Spend(string id, decimal amount, PleoSpendState state) =>
        new(new PleoEntryInfo(id, "spend", null, Instant.FromUtc(2026, 6, 1, 0, 0), amount, "Shop", null, null, false),
            Day, state, null, null);

    private static FinanceBankSources Feed(
        IReadOnlyList<SupplierBankLine> lines, IReadOnlyList<SepaPayoutTransferRow>? transfers = null,
        IReadOnlyList<PleoTopUpRow>? topUps = null, IReadOnlyDictionary<string, Guid>? campLines = null) =>
        new(lines, transfers ?? [], topUps ?? [], campLines ?? new Dictionary<string, Guid>(StringComparer.Ordinal));

    private static FinanceAccountLineVm Account(int num, decimal holded, decimal? source = null, bool sourced = false) =>
        new(num, "A" + num.ToString(System.Globalization.CultureInfo.InvariantCulture), holded,
            sourced || source is not null ? new FinanceAccountSourceVm(source, "/x", source is null ? "not read" : null) : null);

    private static FinanceCashTable Build(
        IReadOnlyList<FinanceAccountLineVm> accounts, FinanceBankSources? bank = null,
        IReadOnlyList<PleoSpendRow>? spend = null, IReadOnlyList<PleoTopUpRow>? topUps = null, decimal reserve = 0m,
        IReadOnlyList<(Guid, decimal)>? campCards = null, IReadOnlyList<Guid>? cardsInReview = null) =>
        FinanceCash.Build(new FinanceCashSources(
            new FinanceLedgerCardsVm([.. accounts.Where(a => a.AccountNum / 100000 != 441)],
                [.. accounts.Where(a => a.AccountNum / 100000 == 441)], [], 0m, []),
            Bank, bank, spend ?? [], topUps ?? [], new Dictionary<int, decimal> { [StoreStripe] = reserve }, StoreStripe,
            campCards ?? [], cardsInReview));

    private static FinanceCashRow BankRow(FinanceBankSources feed, decimal holded = 1000m) =>
        Build([Account(Bank, holded)], feed).Rows.Single();

    [HumansFact]
    public void Build_EveryRow_HoldsTheIdentity()
    {
        var table = Build(
            [Account(Bank, 1000m), Account(Savings, 50m), Account(Pleo, 500m, 300m), Account(StoreStripe, 10m, 90m)],
            Feed([Line("paid", -100m), Line("who", 25m)], [Transfer(100m, "paid")]),
            [Spend("a", -150m, PleoSpendState.Ready), Spend("b", -40m, PleoSpendState.Booked)], reserve: 5m,
            campCards: [(Order, 80m)]);

        table.Rows.Should().OnlyContain(r => r.Holded + r.StillToBook + r.Unexplained == r.Really);
        (table.Holded + table.StillToBook + table.Unexplained).Should().Be(table.Really);
        table.Rows.Select(r => (r.AccountNum, r.StillToBook, r.Unexplained, r.Really)).Should().BeEquivalentTo(
        [
            (Bank, (decimal?)-100m, (decimal?)25m, (decimal?)925m),
            (Savings, 0m, 0m, 50m),
            (Pleo, -150m, -50m, 300m),
            (StoreStripe, 75m, 5m, 90m),
        ]);
    }

    [HumansFact]
    public void BankRow_BookedTransferAwaitingReconcile_CountsNothing()
    {
        var row = BankRow(Feed([Line("l", -100m)], [Transfer(100m, booked: Instant.FromUtc(2026, 11, 15, 0, 0), bookedOn: "l")]));

        (row.Really, row.StillToBook, row.Unexplained, row.UnexplainedLines).Should().Be((1000m, 0m, 0m, 0));
    }

    [HumansFact]
    public void BankRow_BookedTopUpAwaitingReconcile_CountsNothing()
    {
        var row = BankRow(Feed([Line("l", -300m, SupplierBankLineKind.PleoTopUp) with { TopUpId = "t" }],
            topUps: [new PleoTopUpRow("t", Day, 300m, 12)]));

        (row.Really, row.StillToBook).Should().Be((1000m, 0m));
    }

    [HumansFact]
    public void BankRow_OneMatchingBill_IsStillToBook()
    {
        var row = BankRow(Feed([Line("l", -100m, bills: Bill("1", 100m))]));

        (row.StillToBook, row.Unexplained).Should().Be((-100m, 0m));
        row.Items.Should().ContainSingle().Which.Should().Be(
            new FinanceStillToBook(FinanceTodoKind.SupplierBillsPaid, Bank, -100m, "1", Date: Day));
    }

    [HumansFact]
    public void BankRow_TwoCandidateBills_IsUnexplained()
    {
        var row = BankRow(Feed([Line("l", -100m, bills: [Bill("1", 100m), Bill("2", 100m)])]));

        (row.StillToBook, row.Unexplained, row.UnexplainedLines, row.UnexplainedSince).Should().Be((0m, -100m, 1, Day));
    }

    [HumansFact]
    public void BankRow_TwoLinesForOneBill_AreUnexplained()
    {
        var bill = Bill("1", 100m);

        var row = BankRow(Feed([Line("a", -100m, bills: bill), Line("b", -100m, bills: bill)]));

        (row.StillToBook, row.Unexplained, row.UnexplainedLines).Should().Be((0m, -200m, 2));
    }

    [HumansFact]
    public void BankRow_LineTwoQueuesClaim_CountsOnceAsPayout()
    {
        var row = BankRow(Feed([Line("l", -100m, bills: Bill("1", 100m))], [Transfer(100m, "l")]));

        row.Items.Should().ContainSingle().Which.Kind.Should().Be(FinanceTodoKind.PayoutsPaid);
        (row.Really, row.StillToBook).Should().Be((900m, -100m));
    }

    [HumansFact]
    public void BankRow_CampTransferStoreRecorded_IsStillToBook()
    {
        var row = BankRow(Feed([Line("l", 60m)], campLines: new Dictionary<string, Guid>(StringComparer.Ordinal) { ["l"] = Order }));

        (row.StillToBook, row.Unexplained, row.Really).Should().Be((60m, 0m, 1060m));
    }

    [HumansTheory]
    [InlineData("pending", -100, true)]
    [InlineData("reconciled", 0, true)]
    [InlineData("forced_reconciled", 0, true)]
    [InlineData("partial", 0, false)]
    public void BankRow_Status_DecidesWhatCounts(string status, int unexplained, bool read)
    {
        var feed = new[]
        {
            new HoldedBankMovementDto { Id = "l", Date = Day, Amount = -100m, Status = status },
        };

        var row = BankRow(Feed(SupplierRecon.BankLines(feed, new HashSet<string>(StringComparer.Ordinal), [], [])));

        row.Unexplained.Should().Be(read ? unexplained : null);
        row.Really.Should().Be(read ? 1000m + unexplained : null);
    }

    [HumansFact]
    public void BankRow_PartlyReconciledInHolded_CountsTheRest()
    {
        var feed = new[]
        {
            new HoldedBankMovementDto { Id = "l", Date = Day, Amount = -100m, ReconciledAmount = -30m, Status = "partial" },
        };

        var row = BankRow(Feed(SupplierRecon.BankLines(feed, new HashSet<string>(StringComparer.Ordinal), [], [])));

        (row.Really, row.Unexplained).Should().Be((930m, -70m));
    }

    [HumansFact]
    public void BankRow_PartlyBookedByTransfer_CountsTheRest()
    {
        var booked = Transfer(60m, booked: Instant.FromUtc(2026, 11, 15, 0, 0), bookedOn: "l");

        var row = BankRow(Feed([Line("l", -100m) with { Status = "partial" }], [booked]));

        (row.Really, row.Unexplained).Should().Be((960m, -40m));
    }

    [HumansFact]
    public void BankRow_HalfBookedJournalEntry_CountsOnce()
    {
        var open = Transfer(100m, "l");
        var tag = "SEPA payout E" + open.TransferId.ToString("N");
        var feed = Feed([Line("l", -100m)], [open]) with
        {
            Payouts = new FinancePayoutLedger(
            [
                new HoldedLedgerLineInfo(0, 1, 40000002, Instant.FromUtc(2026, 11, 14, 0, 0), "entry", tag, 100m, 0m, "e"),
                new HoldedLedgerLineInfo(0, 2, Bank, Instant.FromUtc(2026, 11, 14, 0, 0), "entry", tag, 0m, 100m, "e"),
            ], DateTimeZone.Utc),
        };

        var row = BankRow(feed, holded: 900m);

        (row.StillToBook, row.Unexplained, row.Really).Should().Be((0m, 0m, 900m));
        row.Items.Should().ContainSingle().Which.Kind.Should().Be(FinanceTodoKind.PayoutsPaid);
    }

    [HumansFact]
    public void BankRow_HalfBookedPartialLine_CountsOnce()
    {
        var open = Transfer(100m, "l") with { HoldedPaymentRefs = "p" };
        var feed = Feed([Line("l", -100m) with { Status = "partial", Reconciled = -60m }], [open]) with
        {
            Payouts = new FinancePayoutLedger(
            [
                new HoldedLedgerLineInfo(1, 1, 40000002, Instant.FromUtc(2026, 11, 14, 0, 0), "payment", null, 60m, 0m, "e"),
                new HoldedLedgerLineInfo(1, 2, Bank, Instant.FromUtc(2026, 11, 14, 0, 0), "payment", null, 0m, 60m, "e"),
            ], DateTimeZone.Utc),
        };

        var row = BankRow(feed, holded: 940m);

        (row.StillToBook, row.Unexplained, row.Really).Should().Be((-40m, 0m, 900m));
    }

    [HumansFact]
    public void BankRow_HalfBookedExtraSameDayPayment_IsUnknown()
    {
        var at = Instant.FromUtc(2026, 11, 14, 0, 0);
        var open = Transfer(100m, "l") with { HoldedPaymentRefs = "p" };
        var feed = Feed([Line("l", -100m)], [open]) with
        {
            Payouts = new FinancePayoutLedger(
            [
                new HoldedLedgerLineInfo(1, 1, 40000002, at, "payment", null, 60m, 0m, "e"),
                new HoldedLedgerLineInfo(1, 2, Bank, at, "payment", null, 0m, 60m, "e"),
                new HoldedLedgerLineInfo(2, 1, 40000002, at, "payment", null, 40m, 0m, "other"),
                new HoldedLedgerLineInfo(2, 2, Bank, at, "payment", null, 0m, 40m, "other"),
            ], DateTimeZone.Utc),
        };

        var row = BankRow(feed, holded: 900m);

        (row.StillToBook, row.Unexplained, row.Really).Should().Be((null, null, null));
        row.Unknown.Should().Contain("do not match what Humans recorded");
    }

    [HumansFact]
    public void BankRow_ReconciledTopUpDebit_LeavesTheOpenOne()
    {
        var feed = new[]
        {
            new HoldedBankMovementDto { Id = "done", Date = Day, Amount = -300m, Status = "reconciled" },
            new HoldedBankMovementDto { Id = "open", Date = Day.PlusDays(2), Amount = -300m, Status = "pending" },
        };
        var lines = SupplierRecon.BankLines(feed, new HashSet<string>(StringComparer.Ordinal),
            [("booked", Day, 300m), ("unbooked", Day.PlusDays(2), 300m)], []);

        var row = BankRow(Feed(lines,
            topUps: [new PleoTopUpRow("booked", Day, 300m, 12), new PleoTopUpRow("unbooked", Day.PlusDays(2), 300m, null)]));

        (row.StillToBook, row.Really).Should().Be((-300m, 700m));
    }

    [HumansFact]
    public void BankRow_NoFeed_IsUnknown()
    {
        var row = BankRow(Feed([]) with { Unread = "no feed" });

        (row.Really, row.StillToBook, row.Unexplained, row.Unknown).Should().Be((null, null, null, "no feed"));
    }

    [HumansFact]
    public void BankRow_UnsplitLines_KeepsReallyThere()
    {
        var row = BankRow(Feed([Line("l", -100m)], [Transfer(100m)]) with { SplitUnread = "pairing unread" });

        (row.Really, row.StillToBook, row.Unexplained, row.Unknown).Should().Be((900m, null, null, "pairing unread"));
    }

    [HumansFact]
    public void BankRow_CampRefundWithABill_IsTheCamps()
    {
        var bill = Bill("1", 100m);
        var feed = Feed([Line("refund", -100m, bills: bill), Line("other", -100m, bills: bill)],
            campLines: new Dictionary<string, Guid>(StringComparer.Ordinal) { ["refund"] = Order });

        var row = BankRow(feed);

        row.Items.Should().BeEquivalentTo(
        [
            new FinanceStillToBook(FinanceTodoKind.CampPayments, Bank, -100m, Order.ToString()),
            new FinanceStillToBook(FinanceTodoKind.SupplierBillsPaid, Bank, -100m, "1", Date: Day),
        ]);
    }

    [HumansFact]
    public void BankRow_ReviewRefundWithABill_IsUnexplained()
    {
        var feed = Feed([Line("refund", -100m, bills: Bill("1", 100m))]) with
        {
            ReviewLines = new Dictionary<string, Guid>(StringComparer.Ordinal) { ["refund"] = Order },
        };

        var row = BankRow(feed);

        (row.StillToBook, row.Unexplained).Should().Be((0m, -100m));
        row.MaybePaid.Should().BeEmpty();
    }

    [HumansFact]
    public void BankRow_LineStoreNames_IsNeverABills()
    {
        var bill = Bill("1", 100m);
        var feed = Feed([Line("refund", -100m, bills: bill), Line("other", -100m, bills: bill)]) with
        {
            StoreLines = new HashSet<string>(StringComparer.Ordinal) { "refund" },
        };

        var row = BankRow(feed);

        row.Items.Should().ContainSingle().Which.Should().Be(
            new FinanceStillToBook(FinanceTodoKind.SupplierBillsPaid, Bank, -100m, "1", Date: Day));
        (row.UnexplainedLines, row.Unexplained).Should().Be((1, -100m));
        row.MaybePaid.Should().BeEmpty();
    }

    [HumansFact]
    public void BankRow_OnlyAProForma_IsUnexplained()
    {
        var row = BankRow(Feed([Line("l", -100m, bills: Bill("1", 100m) with { IsProforma = true })]));

        row.Items.Should().BeEmpty();
        (row.UnexplainedLines, row.Unexplained).Should().Be((1, -100m));
        row.MaybePaid.Should().Equal("1");
    }

    [HumansFact]
    public void Build_UnreadSource_IsUnknownNotZero()
    {
        var table = Build([Account(Pleo, 500m, sourced: true), Account(Savings, 50m)]);

        var pleo = table.Rows.Single(r => r.AccountNum == Pleo);
        (pleo.StillToBook, pleo.Unexplained, pleo.Really, pleo.Unknown).Should().Be((null, null, null, "not read"));
        (table.StillToBook, table.Unexplained, table.Really, table.Holded).Should().Be((null, null, null, 550m));
    }

    [HumansFact]
    public void Build_UnlinkedStripeAccount_CountsAtHoldedsFigure()
    {
        var row = Build([Account(44100009, 40m, sourced: true)]).Rows.Single();

        (row.Kind, row.Really, row.Unexplained).Should().Be((FinanceCashKind.Uncompared, 40m, 0m));
    }

    [HumansFact]
    public void Build_CardBookingInReview_IsUnexplained()
    {
        var table = Build([Account(StoreStripe, 10m, 90m)], campCards: [(Guid.NewGuid(), 30m)], cardsInReview: [Order]);

        var row = table.Rows.Single();
        (row.StillToBook, row.Unexplained).Should().Be((30m, 50m));
        (row.Holded + row.StillToBook + row.Unexplained).Should().Be(row.Really);
        (table.StillToBook, table.Unexplained).Should().Be((30m, 50m));
        row.OrdersInReview.Should().Equal(Order);
    }

    [HumansFact]
    public void BankRow_BookingInReview_IsUnexplained()
    {
        var feed = Feed([Line("l", 60m)]) with
        {
            ReviewLines = new Dictionary<string, Guid>(StringComparer.Ordinal) { ["l"] = Order },
        };

        var row = BankRow(feed);

        (row.StillToBook, row.Unexplained, row.Really).Should().Be((0m, 60m, 1060m));
        row.OrdersInReview.Should().Equal(Order);
    }

    private static readonly LocalDate Read = Day.PlusDays(1);

    private static HoldedBankMovementDto Moved(
        string id, decimal amount, decimal? balance, LocalDate? date = null, string status = "pending") =>
        new() { Id = id, Date = date ?? Day, Amount = amount, Balance = balance, Status = status };

    private static HoldedLedgerLineInfo BankEntry(LocalDate date) =>
        new(1, 1, Bank, date.AtMidnight().InUtc().ToInstant(), null, null, 1m, 0m);

    private static decimal? Balance(
        IReadOnlyList<HoldedBankMovementDto> feed, IReadOnlyList<HoldedLedgerLineInfo>? ledger = null,
        LocalDate? read = null) =>
        FinanceCash.BankBalance(feed, ledger ?? [], read ?? Read, DateTimeZone.Utc);

    [HumansFact]
    public void BankBalance_OneDay_IsChainEnd()
    {
        // Listed out of order, and passing 100 twice on the way.
        Balance(
        [
            Moved("old", 5m, 100m, Day.PlusDays(-1)), Moved("c", 30m, 130m), Moved("a", 10m, 110m),
            Moved("b", -10m, 100m),
        ]).Should().Be(130m);
    }

    [HumansFact]
    public void BankBalance_LineMissingFromTheDay_IsNone() =>
        Balance([Moved("a", 10m, 110m), Moved("c", 30m, 200m)]).Should().BeNull();

    [HumansFact]
    public void BankBalance_LoopBesideTheChain_IsNone() =>
        Balance([Moved("a", 10m, 110m), Moved("b", 5m, 505m), Moved("c", -5m, 500m)]).Should().BeNull();

    [HumansFact]
    public void BankBalance_DayEndingWhereItBegan_IsNone() =>
        Balance([Moved("a", 10m, 110m), Moved("b", -10m, 100m)]).Should().BeNull();

    [HumansFact]
    public void BankBalance_NewestLineWithoutOne_IsNone() =>
        Balance([Moved("old", 5m, 100m, Day.PlusDays(-1)), Moved("a", 10m, null)]).Should().BeNull();

    [HumansFact]
    public void BankBalance_LedgerNeverRead_IsNone() =>
        FinanceCash.BankBalance([Moved("a", 10m, 110m)], [], null, DateTimeZone.Utc).Should().BeNull();

    [HumansTheory]
    [InlineData("reconciled")]
    [InlineData("partial")]
    public void BankBalance_LineTiedSinceLedgerRead_IsNone(string status) =>
        Balance([Moved("a", 10m, 110m, status: status)], read: Day).Should().BeNull();

    [HumansFact]
    public void BankBalance_OpenLineOfTheReadDay_IsGiven() =>
        Balance([Moved("a", 10m, 110m)], read: Day).Should().Be(110m);

    [HumansFact]
    public void BankBalance_LedgerEntryAfterTheNewestLine_IsNone() =>
        Balance([Moved("a", 10m, 110m)], [BankEntry(Day.PlusDays(1))]).Should().BeNull();

    [HumansFact]
    public void BankRow_Balance_IsReallyThere()
    {
        var row = BankRow(Feed([Line("who", 25m)]) with { Balance = 1025m });

        (row.Really, row.Unexplained, row.Remainder).Should().Be((1025m, 25m, 0m));
    }

    [HumansFact]
    public void BankRow_BalanceBeyondLines_LeavesRemainder()
    {
        var row = BankRow(Feed([Line("who", 25m), Line("paid", -100m, bills: Bill("1", 100m))]) with { Balance = 900m });

        (row.Really, row.StillToBook, row.Unexplained, row.Remainder).Should().Be((900m, -100m, 0m, -25m));
        row.UnexplainedLines.Should().Be(1);
    }

    [HumansFact]
    public void BankRow_NoBalance_IsWorkedOutFromTheLines()
    {
        var row = BankRow(Feed([Line("who", 25m)]));

        (row.Really, row.Unexplained, row.Remainder).Should().Be((1025m, 25m, 0m));
    }
}
