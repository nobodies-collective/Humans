using AwesomeAssertions;
using Humans.Expenses.Contracts;
using Humans.Finance.Contracts;
using Humans.Finance.Models;
using Humans.Finance.Services;
using Humans.Pleo.Contracts;
using NodaTime;
using Xunit;

namespace Humans.Finance.Tests;

/// <summary>The cash table is built by <see cref="FinanceCash"/> from the same feed, so these pin the page to its
/// claims.</summary>
public class FinancePayTests
{
    private const int Bank = 57200001;
    private static readonly Instant Read = Instant.FromUtc(2026, 12, 20, 3, 0);
    private static readonly LocalDate First = new(2026, 12, 1);
    private static readonly LocalDate Second = new(2026, 12, 5);

    [HumansFact]
    public void Build_OneLineOneBill_IsPaidAtBank()
    {
        var bill = Bill("1", 100m);

        var vm = FinancePay.Build(Sources([bill], [Line("l", First, -100m, bill)]));

        var row = vm.Bills.Should().ContainSingle().Subject;
        row.State.Should().Be(FinancePayBillState.PaidAtBank);
        row.Lines.Should().Equal(First);
        vm.SuppliersRow.Should().BeNull();
    }

    [HumansFact]
    public void Build_TwoLinesForOneBill_NamesBoth()
    {
        var bill = Bill("1", 100m);

        var vm = FinancePay.Build(Sources([bill], [Line("a", Second, -100m, bill), Line("b", First, -100m, bill)]));

        var row = vm.Bills.Single();
        row.State.Should().Be(FinancePayBillState.MayBePaid);
        row.Lines.Should().Equal(First, Second);
    }

    [HumansFact]
    public void Build_OneLineForTwoBills_PaysNeither()
    {
        SupplierDocVm a = Bill("1", 100m), b = Bill("2", 100m);

        var vm = FinancePay.Build(Sources([a, b], [Line("l", First, -100m, a, b)]));

        vm.Bills.Should().OnlyContain(r => r.State == FinancePayBillState.MayBePaid);
    }

    [HumansTheory]
    [InlineData("payout")]
    [InlineData("camp")]
    [InlineData("store")]
    public void Build_ClaimedLine_IsNotOfferedToABill(string claimer)
    {
        var bill = Bill("1", 100m);
        var order = Guid.NewGuid();
        var named = new Dictionary<string, Guid>(StringComparer.Ordinal) { ["l"] = order };

        var vm = FinancePay.Build(Sources([bill], [Line("l", First, -100m, bill)],
            transfers: claimer is "payout" ? [Transfer(100m, "l")] : [],
            campLines: claimer is "camp" ? named : null,
            storeLines: claimer is "store" ? new HashSet<string>(StringComparer.Ordinal) { "l" } : null));

        vm.Bills.Single().State.Should().Be(FinancePayBillState.NotPaid);
    }

    [HumansFact]
    public void Build_ProForma_IsNeverPaidAtBank()
    {
        var quote = Bill("1", 100m, proforma: true);

        var vm = FinancePay.Build(Sources([quote], [Line("l", First, -100m, quote)]));

        vm.Bills.Single().State.Should().Be(FinancePayBillState.MayBePaid);
    }

    [HumansFact]
    public void Build_UnreadBank_LeavesBillsUnchecked()
    {
        var vm = FinancePay.Build(Sources([Bill("1", 100m)], [], feedUnread: "no feed",
            transfers: [Transfer(30m)]));

        vm.Bills.Single().State.Should().Be(FinancePayBillState.Unchecked);
        vm.BankUnread.Should().Be("no feed");
        vm.Book.Unread.Should().Be("no feed");
    }

    [HumansFact]
    public void Build_NothingSent_HasNothingUnreadToBook()
    {
        var vm = FinancePay.Build(Sources([], [], feedUnread: "no feed"));

        vm.Book.Unread.Should().BeNull();
    }

    [HumansFact]
    public void Build_UnreadSources_AreNamed()
    {
        var vm = FinancePay.Build(Sources([Bill("1", 100m)], []) with
        {
            CreditorsUnavailable = "no creditors",
            Suppliers = new SupplierReconVm(2026, null, Read, null, [], [], [], [], new HashSet<int>()),
        });

        vm.BankFile.Unread.Should().Be("no creditors");
        vm.BillsUnread.Should().NotBeNull();
        vm.Bills.Should().BeEmpty();
    }

    [HumansFact]
    public void Build_StoreNamedLine_IsNotAPossiblePayment()
    {
        var bill = Bill("1", 100m);
        var store = new HashSet<string>(StringComparer.Ordinal) { "c" };

        var vm = FinancePay.Build(Sources([bill],
            [Line("a", First, -100m, bill), Line("b", First, -100m, bill), Line("c", Second, -100m, bill)],
            storeLines: store));

        vm.Bills.Single().Lines.Should().Equal(First, First);
    }

    [HumansFact]
    public void Build_Groups_AddUpToSuppliersRow()
    {
        SupplierDocVm paid = Bill("1", 100m), owed = Bill("2", 40m), quote = Bill("3", 25m, proforma: true);

        var vm = FinancePay.Build(Sources([paid, owed, quote], [Line("l", First, -100m, paid)]));

        vm.Groups.Select(g => (g.Kind, g.Subtotal)).Should().Equal(
            (FinancePayBillGroup.ToPay, -40m), (FinancePayBillGroup.ProForma, -25m),
            (FinancePayBillGroup.PaidAtBank, -100m));
        vm.SuppliersRow!.Amount.Should().Be(-65m);
    }

    [HumansFact]
    public void Build_NoLedger_CannotSayNobodyIsOwed()
    {
        var vm = FinancePay.Build(Sources([], []) with { Cash = null });

        vm.BankFile.Unread.Should().NotBeNull();
    }

    [HumansFact]
    public void Build_PartlyUnreadBank_KeepsThePaidPayout()
    {
        var sources = Sources([], [Line("l", First, -30m)], transfers: [Transfer(30m, "l")]);
        var row = sources.Cash!.Rows.Single();

        var vm = FinancePay.Build(sources with
        {
            Cash = new FinanceCashTable([row with { Unknown = "partly unread", Lines = null }]),
        });

        vm.Book.Unread.Should().Be("partly unread");
        vm.Book.Rows.Should().ContainSingle().Which.Kind.Should().Be(FinanceTodoKind.PayoutsPaid);
    }

    [HumansFact]
    public void Build_Steps_AreToDosRows()
    {
        SupplierDocVm paid = Bill("1", 100m), owed = Bill("2", 40m), quote = Bill("3", 25m, proforma: true);
        var sources = Sources([paid, owed, quote], [Line("l", First, -100m, paid), Line("p", Second, -60m)],
            transfers: [Transfer(60m, "p"), Transfer(10m)]) with
        {
            Queue =
            [
                new ExpenseReportDto
                {
                    Id = Guid.NewGuid(), SubmitterUserId = Guid.NewGuid(), BudgetCategoryId = Guid.NewGuid(),
                    BudgetYearId = Guid.NewGuid(), Status = ExpenseReportStatus.CoordinatorEndorsed,
                    PayeeName = "Ana", PayeeIban = "ES00", Total = 30m, HoldedAccountNumber = 0, CreatedAt = Read, UpdatedAt = Read,
                    Lines = [],
                },
            ],
            Creditors = [new CreditorAccountRow(40000002, "Ana", -20m, 20m,
                [new CreditorContactBinding(Guid.NewGuid(), "c", 40000002, CreditorContactSource.Manual)])],
        };

        var vm = FinancePay.Build(sources);
        var todo = FinanceTodo.Build(sources).Rows;

        vm.Approve.Rows.Concat(vm.BankFile.Rows).Concat(vm.Book.Rows).Should().BeEquivalentTo(todo.Where(r => r.Kind
            is FinanceTodoKind.ExpenseReports or FinanceTodoKind.MembersWeOwe or FinanceTodoKind.PayoutsPaid
            or FinanceTodoKind.PayoutsWaiting));
        vm.Book.Rows.Should().HaveCount(2);
        vm.SuppliersRow!.Amount.Should().Be(-65m).And.Be(vm.Bills
            .Where(b => b.State != FinancePayBillState.PaidAtBank).Sum(b => -b.Doc.PaymentsPending!.Value));
    }

    private static SupplierDocVm Bill(string id, decimal pending, bool proforma = false) =>
        new(id, "F-" + id, "Supplier " + id, "c" + id, new LocalDate(2026, 11, 1), pending, pending, true, proforma, null,
            "https://app.holded.com/" + id);

    private static SupplierBankLine Line(string id, LocalDate date, decimal amount, params SupplierDocVm[] bills) =>
        new(id, date, amount, id, "pending", SupplierBankLineKind.Outgoing, bills);

    private static SepaPayoutTransferRow Transfer(decimal amount, string? candidate = null) =>
        new(Guid.NewGuid(), Guid.NewGuid(), "f.xml", Read, Guid.NewGuid(), Guid.NewGuid(), 40000002, null, "Ana",
            "ES**1234", amount, null, null, null, null, null, null, candidate);

    private static FinanceTodoSources Sources(
        IReadOnlyList<SupplierDocVm> docs, IReadOnlyList<SupplierBankLine> lines,
        IReadOnlyList<SepaPayoutTransferRow>? transfers = null, Dictionary<string, Guid>? campLines = null,
        HashSet<string>? storeLines = null, string? feedUnread = null)
    {
        var cash = FinanceCash.Build(new FinanceCashSources(
            new FinanceLedgerCardsVm([new FinanceAccountLineVm(Bank, "Bank", 1000m)], [], [], 0m, []),
            Bank,
            new FinanceBankSources(lines, transfers ?? [], [],
                campLines ?? new Dictionary<string, Guid>(StringComparer.Ordinal), feedUnread, StoreLines: storeLines),
            [], [], new Dictionary<int, decimal>(), null, []));
        return new(cash, new FinanceLedgerCardsVm([], [], [], 0m, []), [], null,
            new ExpenseReconReport(null, null, null, [], [], [], [], new ExpenseReconTotals(0, 0, 0, 0, 0, 0m, 0, 0)),
            new SupplierReconVm(2026, Read, Read, feedUnread, [], [], lines, docs, new HashSet<int>()),
            transfers ?? [], [], [], [],
            new PleoReconcileVm(new PleoWalletBalance(0m, Read), 0m, Read, null,
                new PleoLedgerView([], [], [], [], [], [], [], new HashSet<string>(StringComparer.Ordinal)), [], null),
            []);
    }
}
