using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Base.Authorization;
using Humans.Budget.Contracts;
using Humans.Expenses.Contracts;
using Humans.Finance.Contracts;
using Humans.Finance.Data;
using Humans.Finance.Domain;
using Humans.Finance.Models;
using Humans.Finance.Services;
using Humans.Holded.Contracts;
using Humans.Pleo.Contracts;
using Humans.Store.Contracts;
using Humans.Stripe.Contracts;
using Humans.Tickets.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;
using Xunit;

namespace Humans.Finance.Tests;

public class FinanceTodoServiceTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 20, 2, 50);

    private readonly FakeCurrentUserContext _caller = new();
    private readonly IHoldedService _holded = TestContacts.Holded();
    private readonly IPleoService _pleo = Substitute.For<IPleoService>();
    private readonly IFinanceService _finance = Substitute.For<IFinanceService>();
    private readonly IStoreAccountingRead _store = Substitute.For<IStoreAccountingRead>();
    private readonly IFinanceRepository _repo = Substitute.For<IFinanceRepository>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly IFinanceAdminService _financeAdmin = Substitute.For<IFinanceAdminService>();
    private readonly IExpenseReportService _expenses = Substitute.For<IExpenseReportService>();

    public FinanceTodoServiceTests()
    {
        _holded.GetLedgerSyncedAtAsync(Arg.Any<CancellationToken>()).Returns((Instant?)null);
        _holded.GetContactsAsync(Arg.Any<CancellationToken>()).Returns(new HoldedContactMirror(null, []));
        _repo.GetCreditorContactsAsync(Arg.Any<CancellationToken>()).Returns([]);
        _finance.ListCreditorAccountsAsync(Arg.Any<CancellationToken>()).Returns(([], [], "not read"));
        _repo.GetOpenManualTodoItemsAsync(Arg.Any<CancellationToken>()).Returns([]);
        _finance.GetExpenseReconAsync(Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(ExpenseRecon.Unavailable(null, "never synced"));
        _finance.GetUnmatchedAsync(Arg.Any<CancellationToken>()).Returns([]);
        _financeAdmin.GetSepaPayoutsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(([], null, [], null, null));
        _expenses.GetReviewQueueAsync(Arg.Any<CancellationToken>()).Returns([]);
        _store.GetPaymentsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        _store.GetCampInvoicingAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        _repo.GetSettingsAsync(Arg.Any<CancellationToken>()).Returns(new FinanceSettings());
        _repo.GetPleoBookingClaimsAsync(Arg.Any<CancellationToken>()).Returns(new HashSet<string>(StringComparer.Ordinal));
        _repo.GetPleoReceiptUploadsAsync(Arg.Any<CancellationToken>()).Returns([]);
        _holded.GetPurchaseDocumentsAsync(Arg.Any<CancellationToken>())
            .Returns(new HoldedPurchaseDocMirror(null, "Idle", null, 0, null, []));
    }

    private FinanceTodoService Make(SepaOptions? sepa = null, IStripeMirrorService? stripe = null)
    {
        var clock = new FakeClock(Now);
        var budget = Substitute.For<IBudgetService>();
        var overview = new FinanceOverviewService(FixedOrgTimeZone.Madrid, _holded, _finance,
            _financeAdmin, budget,
            new CashFlowService(budget, Substitute.For<ITicketService>()), _pleo,
            stripe ?? Substitute.For<IStripeMirrorService>(), _store,
            Microsoft.Extensions.Options.Options.Create(sepa ?? new SepaOptions()), _repo, _audit,
            TestFinanceCaller.Create(_caller), clock);
        var pleo = new PleoBooking(FixedOrgTimeZone.Madrid, _pleo, _holded, Substitute.For<IHoldedWrite>(), _repo, _audit,
            new PleoBookingState(), TestFinanceCaller.Create(_caller), clock, NullLogger<PleoBooking>.Instance);
        return new FinanceTodoService(FixedOrgTimeZone.Madrid, clock, overview, pleo, _finance, _store,
            _financeAdmin, _expenses, stripe ?? Substitute.For<IStripeMirrorService>(), _holded,
            Microsoft.Extensions.Options.Options.Create(sepa ?? new SepaOptions()), _repo, _audit,
            TestFinanceCaller.Create(_caller));
    }

    [HumansFact]
    public async Task GetAsync_UnsyncedLedger_ComparesNoAccount()
    {
        _holded.GetChartAsync(Arg.Any<CancellationToken>())
            .Returns([new HoldedChartAccountInfo(62900001, "Open", null, false, 5m)]);
        _holded.GetAccountBalancesAsync(Arg.Any<CancellationToken>()).Returns(new Dictionary<int, decimal>());

        var vm = await Make().GetAsync();

        vm.Checks!.Single(c => string.Equals(c.Name, "Our copy of Holded against Holded", StringComparison.Ordinal))
            .IsUnread.Should().BeTrue();
    }

    [HumansFact]
    public async Task GetAsync_ArchivedAccountDiffers_IsNotListed()
    {
        _holded.GetLedgerSyncedAtAsync(Arg.Any<CancellationToken>()).Returns(Now);
        _holded.GetLedgerLinesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        _holded.GetChartAsync(Arg.Any<CancellationToken>()).Returns([
            new HoldedChartAccountInfo(62900001, "Open", null, false, 5m),
            new HoldedChartAccountInfo(62900002, "Archived", null, true, 5m),
        ]);
        _holded.GetAccountBalancesAsync(Arg.Any<CancellationToken>()).Returns(new Dictionary<int, decimal>());

        var vm = await Make().GetAsync();

        vm.Rows.Where(r => r.Kind == FinanceTodoKind.LedgerCopyDiffers).Select(r => r.WhatUrl)
            .Should().Equal("/Holded/Accounts/62900001");
    }

    [HumansFact]
    public async Task GetAsync_RecordedRefund_NamesItsBankLine()
    {
        var order = Guid.NewGuid();
        _store.GetPaymentsAsync(2026, Arg.Any<CancellationToken>()).Returns([
            new AccountingPaymentDto(2026, order, OrderCounterpartyType.Camp, "Olive Odyssey", Guid.NewGuid(), -20m,
                "Refund", null, "line", Now),
        ]);

        var vm = await Make().GetAsync();

        vm.CampRefundLines.Should().ContainKey("line").WhoseValue
            .Should().Be(new FinanceCampRefund(order, "Olive Odyssey"));
    }

    [HumansFact]
    public async Task GetAsync_StoreMoney_LandsOnItsCashRows()
    {
        var order = Guid.NewGuid();
        _holded.GetLedgerSyncedAtAsync(Arg.Any<CancellationToken>()).Returns(Now);
        _holded.GetChartAsync(Arg.Any<CancellationToken>()).Returns([
            new HoldedChartAccountInfo(57200001, "Bank", null, false, 0m),
            new HoldedChartAccountInfo(44100003, "Stripe", null, false, 0m),
        ]);
        _holded.GetAccountBalancesAsync(Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, decimal> { [57200001] = 1000m });
        _holded.GetLedgerLinesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        _holded.GetPurchaseDocumentsAsync(Arg.Any<CancellationToken>())
            .Returns(new HoldedPurchaseDocMirror(Now, "Idle", null, 0, null, []));
        _holded.GetBankMovementsAsync("treasury", Arg.Any<LocalDate>(), Arg.Any<LocalDate>(), Arg.Any<CancellationToken>())
            .Returns(new HoldedBankMovementMirror(Now,
            [
                new HoldedBankMovementDto { Id = "line", Date = new LocalDate(2026, 12, 1), Amount = 30m, Status = "pending" },
            ]));
        _repo.GetStripeLedgerLinksAsync(Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, string> { [44100003] = "acct_store" });
        var stripe = Substitute.For<IStripeMirrorService>();
        stripe.GetAccountsAsync(Arg.Any<CancellationToken>())
            .Returns([new StripeAccount("acct_store", "Store", 50m, 0m, Now)]);
        stripe.GetAccountActivityAsync(Arg.Any<CancellationToken>()).Returns([]);
        _store.GetCampInvoicingAsync(2026, Arg.Any<CancellationToken>()).Returns([
            new AccountingCampInvoicingDto(order, "Camp", OrderState.Open, 80m, 0m, null, Now, 50m, 30m),
        ]);
        _store.GetPaymentsAsync(2026, Arg.Any<CancellationToken>()).Returns([
            new AccountingPaymentDto(2026, order, OrderCounterpartyType.Camp, "Camp", Guid.NewGuid(), 30m,
                "BankTransfer", null, "line", Now),
        ]);

        var vm = await Make(new SepaOptions { TreasuryAccountId = "treasury", TreasuryLedgerAccount = 57200001 }, stripe)
            .GetAsync();

        vm.Cash!.Rows.Select(r => (r.AccountNum, r.StillToBook, r.Unexplained, r.Really)).Should().Equal(
            (57200001, 30m, 0m, 1030m), (44100003, 50m, 0m, 50m));
    }

    private static readonly LocalDate LineDate = new(2026, 12, 1);
    private static readonly SepaOptions Treasury =
        new() { TreasuryAccountId = "treasury", TreasuryLedgerAccount = 57200001 };

    private void SyncedBank(decimal balance, HoldedBankMovementDto line)
    {
        _holded.GetLedgerSyncedAtAsync(Arg.Any<CancellationToken>()).Returns(Now);
        _holded.GetChartAsync(Arg.Any<CancellationToken>())
            .Returns([new HoldedChartAccountInfo(57200001, "Bank", null, false, 0m)]);
        _holded.GetAccountBalancesAsync(Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, decimal> { [57200001] = balance });
        _holded.GetLedgerLinesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        _holded.GetPurchaseDocumentsAsync(Arg.Any<CancellationToken>())
            .Returns(new HoldedPurchaseDocMirror(Now, "Idle", null, 0, null, []));
        _holded.GetBankMovementsAsync("treasury", Arg.Any<LocalDate>(), Arg.Any<LocalDate>(), Arg.Any<CancellationToken>())
            .Returns(new HoldedBankMovementMirror(Now, [line]));
    }

    [HumansFact]
    public async Task GetAsync_HalfBookedPayout_CountsPostedOnce()
    {
        // Holded took 60 of the 100 on a document and refused the rest: the row is unbooked, the ledger holds the 60.
        SyncedBank(940m, new HoldedBankMovementDto { Id = "line", Date = LineDate, Amount = -100m, Status = "pending" });
        var paidAt = LineDate.AtMidnight().InZoneStrictly(FixedOrgTimeZone.Madrid.Zone).ToInstant();
        _holded.GetLedgerLinesAsync(40000002, Arg.Any<CancellationToken>())
            .Returns([new HoldedLedgerLineInfo(7, 1, 40000002, paidAt, "payment", null, 60m, 0m, "e1")]);
        _holded.GetLedgerLinesAsync(57200001, Arg.Any<CancellationToken>())
            .Returns([new HoldedLedgerLineInfo(7, 2, 57200001, paidAt, "payment", null, 0m, 60m, "e1")]);
        _financeAdmin.GetSepaPayoutsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns((
            [new SepaPayoutTransferRow(Guid.NewGuid(), Guid.NewGuid(), "f.xml", Now, Guid.NewGuid(), Guid.NewGuid(),
                40000002, null, "Ana", "ES**1234", 100m, null, null, null, null, "pay-1", null, "line")],
            null, [], null, null));

        var vm = await Make(Treasury).GetAsync();

        var bank = vm.Cash!.Rows.Single();
        (bank.StillToBook, bank.Unexplained, bank.Really).Should().Be((-40m, 0m, 900m));
        vm.Rows.Single(r => r.Kind == FinanceTodoKind.PayoutsPaid).Amount.Should().Be(-40m);
    }

    [HumansFact]
    public async Task GetAsync_StoreLine_IsNoTopUp()
    {
        SyncedBank(1000m, new HoldedBankMovementDto { Id = "line", Date = LineDate, Amount = -300m, Status = "pending" });
        _store.GetPaymentsAsync(2026, Arg.Any<CancellationToken>()).Returns([
            new AccountingPaymentDto(2026, Guid.NewGuid(), OrderCounterpartyType.Camp, "Camp", Guid.NewGuid(), -300m,
                "Refund", null, "line", Now),
        ]);
        _pleo.GetSettledEntriesAsync(Arg.Any<LocalDate>(), Arg.Any<LocalDate>(), Arg.Any<CancellationToken>())
            .Returns([
                new PleoEntryInfo("load", "WALLET", "COMPLETED",
                    LineDate.AtMidnight().InZoneStrictly(FixedOrgTimeZone.Madrid.Zone).ToInstant(), 300m,
                    null, null, null, false),
            ]);

        var vm = await Make(Treasury).GetAsync();

        var bank = vm.Cash!.Rows.Single();
        (bank.StillToBook, bank.Unexplained, bank.Really).Should().Be((0m, -300m, 700m));
        vm.Rows.Should().NotContain(r => r.Kind == FinanceTodoKind.CardTopUps
            && r.Amount == -300m);
    }

    [HumansFact]
    public async Task GetAsync_LastYearsOrder_IsListed()
    {
        _store.GetCampInvoicingAsync(2025, Arg.Any<CancellationToken>()).Returns([
            new AccountingCampInvoicingDto(Guid.NewGuid(), "Olive Odyssey", OrderState.Open, 120m, 0m, null, Now, 0m, 0m),
        ]);
        _store.GetCampInvoicingAsync(2026, Arg.Any<CancellationToken>()).Returns([]);

        var vm = await Make().GetAsync();

        vm.Rows.Should().ContainSingle(r => r.Kind == FinanceTodoKind.CampPayments);
    }

    [HumansFact]
    public void NetPosition_InvoicedPaidUnbooked_CountsOnce()
    {
        AccountingCampInvoicingDto Paid(OrderState state) =>
            new(Guid.NewGuid(), "Camp", state, 100m, 0m, null, Now, 100m, 0m);

        var received = FinanceTodoService.ReceivedNotBooked([Paid(OrderState.InvoiceIssued), Paid(OrderState.Open)]);

        // The 100 is in the cash and, until booked, still in the camp's 430 account.
        var cash = new FinanceCashTable([new FinanceCashRow(44100003, "Stripe", FinanceCashKind.Stripe, 0m, 100m, 0m, 100m, [])]);
        var ledger = new FinanceLedgerCardsVm([], [], [new FinanceAccountLineVm(430, "Customers", 100m)], 0m, []);
        new FinanceOverviewVm(Now, cash, ledger, new FinanceOwedVm(0m, 0m, 0m, 0m, 0m, PaidKnown: true), 0, 0, null,
            null, null, received).NetPosition.Should().Be(100m);
    }

    [HumansTheory]
    [InlineData("   ", "Write what is still open.")]
    [InlineData(null, "Keep the item to 200 characters; it has 201.")]
    public async Task AddManualItem_BadText_RefusedUnwritten(string? text, string refusal)
    {
        (await Make().As(_caller, Guid.NewGuid()).AddManualItemAsync(text ?? new string('x', 201), null))
            .Should().Be(refusal);

        await _repo.DidNotReceive().AddManualTodoItemAsync(Arg.Any<ManualTodoItem>(), Arg.Any<CancellationToken>());
        _audit.ReceivedCalls().Should().BeEmpty();
    }

    [HumansFact]
    public async Task AddManualItem_Text_StoredWithAudit()
    {
        var actor = Guid.NewGuid();

        (await Make().As(_caller, actor).AddManualItemAsync("  Ice bill, not booked ", 20m)).Should().BeNull();

        await _repo.Received(1).AddManualTodoItemAsync(
            Arg.Is<ManualTodoItem>(i => i.Text == "Ice bill, not booked" && i.Amount == 20m && i.CreatedAt == Now),
            Arg.Any<CancellationToken>());
        await _audit.Received(1).LogAsync(FinanceAuditActions.FinanceManualTodoItemAdded, Arg.Any<string>(),
            Arg.Any<Guid>(), Arg.Is<string>(d => d.Contains("Ice bill, not booked")));
    }

    [HumansFact]
    public async Task AddManualItem_NotFinanceAdmin_Denied()
    {
        var roles = Substitute.For<Humans.Auth.Contracts.ISystemRoleService>();
        var service = new FinanceTodoService(FixedOrgTimeZone.Madrid, new FakeClock(Now), null!, TestPleo.Booking(),
            _finance, _store, _financeAdmin, _expenses, Substitute.For<IStripeMirrorService>(), _holded,
            Microsoft.Extensions.Options.Options.Create(new SepaOptions()), _repo, _audit,
            TestFinanceCaller.Create(_caller, roles));

        var add = () => service.As(_caller, Guid.NewGuid()).AddManualItemAsync("Ice bill", null);

        await add.Should().ThrowAsync<AccessDeniedException>();
        await _repo.DidNotReceive().AddManualTodoItemAsync(Arg.Any<ManualTodoItem>(), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task MarkManualItemDone_OpenItem_AuditedOnce()
    {
        var item = new ManualTodoItem { Id = Guid.NewGuid(), Text = "Ice bill", CreatedAt = Now };
        _repo.GetOpenManualTodoItemsAsync(Arg.Any<CancellationToken>()).Returns([item]);
        _repo.MarkManualTodoItemDoneAsync(item.Id, Now, Arg.Any<CancellationToken>()).Returns(true);
        var actor = Guid.NewGuid();
        var service = Make().As(_caller, actor);

        (await service.MarkManualItemDoneAsync(item.Id)).Should().BeTrue();
        (await service.MarkManualItemDoneAsync(Guid.NewGuid())).Should().BeFalse();

        await _audit.Received(1).LogAsync(FinanceAuditActions.FinanceManualTodoItemDone, Arg.Any<string>(),
            item.Id, Arg.Is<string>(d => d.Contains("Ice bill")));
    }
}
