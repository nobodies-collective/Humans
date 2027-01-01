using System.Globalization;
using AwesomeAssertions;
using Humans.Expenses.Contracts;
using Humans.Finance.Contracts;
using Humans.Finance.Models;
using Humans.Finance.Services;
using Humans.Pleo.Contracts;
using Humans.Store.Contracts;
using NodaTime;

namespace Humans.Finance.Tests;

public class FinanceTodoTests
{
    private const int Bank = 57200001;
    private static readonly Instant Read = Instant.FromUtc(2026, 12, 20, 3, 0);

    private static AccountingCampInvoicingDto Camp(string name, decimal total, decimal balance, string? refusal = null,
        bool open = true) => new(Guid.NewGuid(), name, open ? OrderState.Open : OrderState.InvoiceIssued, total,
        balance, refusal, Instant.FromUtc(2026, 6, 1, 0, 0), 0m, 0m);

    private static SupplierDocVm Doc(string id, decimal total, decimal? pending) =>
        new(id, "", "Supplier " + id, "c" + id, new LocalDate(2026, 3, 1), total, pending, true, false, null,
            "https://app.holded.com/" + id);

    private static CreditorAccountRow Creditor(int num, decimal balance, bool bound) =>
        new(num, "Legal Name " + num.ToString(CultureInfo.InvariantCulture), balance, Math.Max(0m, -balance),
            bound ? [new CreditorContactBinding(Guid.NewGuid(), "c", num, CreditorContactSource.Manual)] : []);

    private static ExpenseReconReport NoRecon(string? unavailable = null) =>
        new(null, null, unavailable, [], [], [], [], new ExpenseReconTotals(0, 0, 0, 0, 0, 0m, 0, 0));

    private static FinanceTodoSources Sources(
        FinanceCashTable? cash = null, string? creditorsUnavailable = null, IReadOnlyList<SupplierDocVm>? docs = null,
        IReadOnlyList<AccountingCampInvoicingDto>? camps = null, string? reconUnavailable = null,
        Instant? docsReadAt = null, bool docsUnread = false, IReadOnlyList<int>? ledgerDiffers = null,
        IReadOnlyList<PleoChangeRow>? changed = null) =>
        new(cash ?? new FinanceCashTable([]), new FinanceLedgerCardsVm([], [], [], 0m, []), [], creditorsUnavailable,
            NoRecon(reconUnavailable),
            new SupplierReconVm(2026, docsUnread ? null : docsReadAt ?? Read, Read, null, [], [], [], docs ?? [], new HashSet<int>()),
            [], [], [], camps ?? [],
            new PleoReconcileVm(new PleoWalletBalance(0m, Read), 0m, Read, null,
                new PleoLedgerView([], [], [], [], [], [], changed ?? [], new HashSet<string>(StringComparer.Ordinal)),
                [], null),
            ledgerDiffers ?? []);

    [HumansFact]
    public void Kinds_EachLandsInOneSection() =>
        Enum.GetValues<FinanceTodoKind>().GroupBy(k => k.Section())
            .ToDictionary(g => g.Key, g => g.Count()).Should().BeEquivalentTo(new Dictionary<FinanceTodoSection, int>
            {
                [FinanceTodoSection.Fix] = 10,
                [FinanceTodoSection.Book] = 6,
                [FinanceTodoSection.Pay] = 5,
                [FinanceTodoSection.Tidy] = 2,
                [FinanceTodoSection.ComingUp] = 5,
            });

    [HumansFact]
    public void Build_FrozenPayees_OneRowBeforePayingMembers()
    {
        var (rows, _, _) = FinanceTodo.Build(Sources() with
        {
            Creditors = [new CreditorAccountRow(41000001, "x", -10m, 10m, [new(Guid.NewGuid(), "c", 41000001, CreditorContactSource.Auto)])
            {
                NotPayableReason = "frozen",
            }],
            FrozenPayees = 1,
        });

        rows.Where(r => r.Section == FinanceTodoSection.Pay).Select(r => (r.Kind, r.What, r.Amount)).Should().Equal(
            (FinanceTodoKind.FrozenPayees, "1 member", null),
            (FinanceTodoKind.MembersWeOwe, "0 ready, 1 cannot be paid yet", 0m));
    }

    [HumansFact]
    public void Build_BookRows_AddUpToTheCashTable()
    {
        var cash = FinanceCash.Build(new FinanceCashSources(
            new FinanceLedgerCardsVm(
                [new FinanceAccountLineVm(Bank, "Bank", 1000m)],
                [new FinanceAccountLineVm(44100003, "Stripe", 0m, new FinanceAccountSourceVm(70m, "/x"))], [], 0m, []),
            Bank,
            new FinanceBankSources(
                [new SupplierBankLine("b", new LocalDate(2026, 11, 1), -30m, "Shop", "pending",
                    SupplierBankLineKind.Outgoing, [Doc("1", 30m, 30m)])],
                [], [], new Dictionary<string, Guid>(StringComparer.Ordinal)),
            [], [], new Dictionary<int, decimal> { [44100003] = 5m }, 44100003, [(Guid.NewGuid(), 75m)]));

        var (rows, _, _) = FinanceTodo.Build(Sources(cash));

        rows.Where(r => r.Section == FinanceTodoSection.Book).Select(r => (r.Kind, r.Amount)).Should().Equal(
            (FinanceTodoKind.CampPayments, 75m), (FinanceTodoKind.SupplierBillsPaid, -30m),
            (FinanceTodoKind.StripeReserve, -5m));
        rows.Where(r => r.Section == FinanceTodoSection.Book).Sum(r => r.Amount).Should().Be(cash.StillToBook);
    }

    [HumansFact]
    public void BillRows_PaidAtBank_IsNotPaidAgain()
    {
        var cash = new FinanceCashTable([new FinanceCashRow(Bank, "Bank", FinanceCashKind.Bank, 0m, -100m, 0m, -100m,
            [new FinanceStillToBook(FinanceTodoKind.SupplierBillsPaid, Bank, -100m, "1")])]);

        var row = FinanceTodo.BillRows([Doc("1", 100m, 100m), Doc("2", 50m, 20m), Doc("3", 40m, 0m)], cash)
            .Should().ContainSingle().Subject;

        row.Amount.Should().Be(-20m);
    }

    [HumansFact]
    public void OwingBills_CentsLeft_CountAsPaid()
    {
        FinanceTodo.OwingBills([Doc("1", 656.16m, 0.01m), Doc("2", 100m, 0.05m), Doc("3", 0.03m, 0.03m)])
            .Select(d => d.Id).Should().BeEquivalentTo(["2", "3"]);
    }

    [HumansFact]
    public void BillRows_UnexplainedLineMatches_SaysMayBePaid()
    {
        var cash = new FinanceCashTable([new FinanceCashRow(Bank, "Bank", FinanceCashKind.Bank, 0m, 0m, -100m, -100m,
            [], MaybePaid: ["1"])]);

        var row = FinanceTodo.BillRows([Doc("1", 100m, 100m), Doc("2", 50m, 50m)], cash).Single();

        row.What.Should().Be("2 bills, 1 may already be paid");
    }

    [HumansFact]
    public void Build_UnreadBankFeed_IsNotNoBankLine()
    {
        var cash = new FinanceCashTable([new FinanceCashRow(Bank, "Bank", FinanceCashKind.Bank, 0m, null, null, null, [],
            "no feed")]);
        var sent = new SepaPayoutTransferRow(Guid.NewGuid(), Guid.NewGuid(), "f.xml", Read, Guid.NewGuid(),
            Guid.NewGuid(), 40000002, null, "Ana", "ES**1234", 30m, null, null, null, null, null, null, null);

        var (rows, _, _) = FinanceTodo.Build(Sources(cash, docs: [Doc("1", 100m, 100m)]) with { Transfers = [sent] });

        rows.Single(r => r.Kind == FinanceTodoKind.PayoutsWaiting).What.Should().EndWith("payments at the bank could not be checked");
        rows.Single(r => r.Kind == FinanceTodoKind.UnpaidBills).What
            .Should().EndWith("payments at the bank could not be checked");
    }

    [HumansFact]
    public void CampRows_Balance_PicksSection()
    {
        var rows = FinanceTodo.CampRows([
            Camp("Ready", 100m, 0m),
            Camp("Refused", 90m, 0m, "No tax id"),
            Camp("Owes", 80m, 30m),
            Camp("Refund", 70m, -20m),
            Camp("Closed", 60m, -5m, open: false),
        ]).ToList();

        rows.Select(r => (r.Kind, r.Section, r.Amount)).Should().BeEquivalentTo(
        [
            (FinanceTodoKind.CampRefunds, FinanceTodoSection.Pay, (decimal?)-20m),
            (FinanceTodoKind.CampsNotReady, FinanceTodoSection.Tidy, null),
            (FinanceTodoKind.CampsOweUs, FinanceTodoSection.ComingUp, 30m),
        ]);
    }

    [HumansFact]
    public void CampRows_BookingNeedsReview_IsFix() =>
        FinanceTodo.CampRows([Camp("Half booked", 100m, 0m, open: false) with { UnbookedCardEur = null }])
            .Should().ContainSingle().Which.Kind.Should().Be(FinanceTodoKind.BookingNeedsReview);

    [HumansFact]
    public void CreditorRows_Sign_SplitsOwedFromOwing()
    {
        var rows = FinanceTodo.CreditorRows([
            Creditor(40000001, 25m, bound: false),
            Creditor(40000002, -25m, bound: false),
            Creditor(40000003, -15m, bound: true),
            Creditor(40000004, 5m, bound: true),
        ]).ToList();

        rows.Select(r => (r.Kind, r.Amount, r.Member is not null)).Should().Equal(
            (FinanceTodoKind.SuppliersInDebit, 25m, false),
            (FinanceTodoKind.MembersOweUs, 5m, true),
            (FinanceTodoKind.MembersWeOwe, -15m, false));
        rows.Where(r => r.Member is not null).Should().OnlyContain(r => !r.Name.Contains("Legal Name"));
    }

    [HumansFact]
    public void QueueRows_Status_SplitsPayFromComingUp()
    {
        static ExpenseReportDto Report(ExpenseReportStatus status, decimal total) => new()
        {
            Id = Guid.NewGuid(),
            SubmitterUserId = Guid.NewGuid(),
            HoldedAccountNumber = 0,
            BudgetCategoryId = null,
            BudgetYearId = null,
            Status = status,
            PayeeName = "n",
            PayeeIban = "i",
            Total = total,
            CreatedAt = Read,
            UpdatedAt = Read,
            Lines = [],
        };

        var rows = FinanceTodo.QueueRows(
            [Report(ExpenseReportStatus.CoordinatorEndorsed, 12m), Report(ExpenseReportStatus.Submitted, 7m)]);

        rows.Select(r => (r.Section, r.Amount)).Should().Equal(
            (FinanceTodoSection.Pay, -12m), (FinanceTodoSection.ComingUp, -7m));
    }

    [HumansFact]
    public void DoubledBills_OtherYears_AreListed()
    {
        var docs = new[]
        {
            Doc("1", 121m, 0m) with { ContactId = "w", Date = new LocalDate(2023, 9, 1) },
            Doc("2", 121m, 0m) with { ContactId = "w", Date = new LocalDate(2023, 9, 4) },
        };

        FinanceTodo.DoubledBills(SupplierRecon.Duplicates(docs, null)).Should().ContainSingle()
            .Which.Amount.Should().Be(-121m);
    }

    [HumansFact]
    public void DoubledBills_QuoteOnTwoBills_CountsOnce()
    {
        var docs = new[]
        {
            Doc("a", 500m, 0m) with { ContactId = "t", DocNumber = "F-1" },
            Doc("b", 500m, 0m) with { ContactId = "t", DocNumber = "F-2" },
            Doc("q", 500m, 0m) with { ContactId = "t", IsProforma = true },
        };

        var rows = FinanceTodo.DoubledBills(SupplierRecon.Duplicates(docs, null)).ToList();

        rows.Should().HaveCount(2);
        rows.Sum(r => r.Amount).Should().Be(-500m);
    }

    [HumansFact]
    public void ExpensesCheck_UnreadReport_IsUnread() =>
        FinanceTodo.ExpensesCheck(NoRecon("never synced")).IsUnread.Should().BeTrue();

    [HumansFact]
    public void Build_Checks_HoldExactlyTheFixRows()
    {
        var cash = new FinanceCashTable([
            new FinanceCashRow(Bank, "Bank", FinanceCashKind.Bank, 0m, 0m, -40m, -40m, []),
            new FinanceCashRow(44100001, "Stripe", FinanceCashKind.Stripe, 5m, 0m, 0m, 5m, []),
            new FinanceCashRow(57000000, "Cash box", FinanceCashKind.Uncompared, 5m, 0m, 0m, 5m, []),
        ]);
        var docs = new[]
        {
            Doc("1", 121m, 0m) with { ContactId = "w" }, Doc("2", 121m, 0m) with { ContactId = "w" },
        };

        var (rows, _, checks) = FinanceTodo.Build(Sources(cash, docs: docs, ledgerDiffers: [57200001, 62900000]));

        checks.SelectMany(c => c.Rows).Should().BeEquivalentTo(rows.Where(r => r.Section == FinanceTodoSection.Fix));
        checks.Where(c => c.IsOff).Select(c => (c.Name, c.Amount)).Should().Equal(
            ("Bank against Holded", -40m), ("Supplier bills booked twice", -121m),
            ("Our copy of Holded against Holded", null));
        checks.Single(c => string.Equals(c.Name, "Our copy of Holded against Holded", StringComparison.Ordinal))
            .Rows.Should().HaveCount(2);
        checks.Should().Contain(c => string.Equals(c.Name, "Stripe against Holded", StringComparison.Ordinal) && !c.IsOff && !c.IsUnread);
        checks.Should().NotContain(c => c.Name.StartsWith("Cash box", StringComparison.Ordinal));
    }

    [HumansFact]
    public void Build_UnreadSource_IsNeitherOffNorAgreeing()
    {
        var cash = new FinanceCashTable([new FinanceCashRow(44100001, "Stripe", FinanceCashKind.Stripe, 5m, null, null,
            null, [], "no balance")]);

        var (_, _, checks) = FinanceTodo.Build(Sources(cash, docsUnread: true));

        checks.Where(c => c.IsUnread).Select(c => c.Name).Should().Contain(
            ["Stripe against Holded", "Supplier bills booked twice", "Expense documents booked twice"]);
    }

    [HumansFact]
    public void Build_CardEntryChangedAfterBooking_IsOff()
    {
        var change = new PleoChangeRow("p1", null, new Dictionary<int, decimal>(), "Gone from Pleo", []);

        var (_, _, checks) = FinanceTodo.Build(Sources(changed: [change]));

        checks.Single(c => string.Equals(c.Name, "Card entries changed after booking", StringComparison.Ordinal)).IsOff.Should().BeTrue();
    }

    [HumansFact]
    public void Build_DoubledExpenseLine_LeadsToTheLedgerRecon()
    {
        var line = new ExpenseReconLine(Guid.NewGuid(), null, Guid.NewGuid(), "M", "d", 22.40m, new LocalDate(2026, 10, 19),
            "", ExpenseReconLineStatus.Duplicated, null, 41000004, 1, null, [2], 22.40m);

        var (_, _, checks) = FinanceTodo.Build(Sources() with { Expenses = NoRecon() with { Lines = [line] } });

        checks.Where(c => c.IsOff).Select(c => (c.Name, c.Amount, c.Rows[0].Url))
            .Should().Equal(("Expense reports against Holded", -22.40m, "/Finance/ExpenseRecon"));
    }

    [HumansFact]
    public void DuplicatesCheck_PlanListsDocuments_IsOff()
    {
        var line = new HoldedDuplicateLine(Guid.NewGuid(), Guid.NewGuid(), "d", 20m, "kept", ["twin"], []);

        var check = FinanceTodo.DuplicatesCheck(new HoldedDuplicatesVm(
            [new HoldedDuplicateMember(Guid.NewGuid(), "Ana", "c", 41000001, [line], [])], [], null));

        (check.IsOff, check.Amount).Should().Be((true, -20m));
    }

    [HumansFact]
    public void Build_UnreadSources_AreNamed()
    {
        var cash = new FinanceCashTable([new FinanceCashRow(Bank, "Bank", FinanceCashKind.Bank, 0m, null, null, null, [],
            "no feed")]);

        var (rows, notShown, _) = FinanceTodo.Build(Sources(cash, "not read", reconUnavailable: "never synced", docsUnread: true));

        notShown.Should().HaveCount(4).And.Contain("Bank: no feed.");
        rows.Should().BeEmpty();
    }
}
