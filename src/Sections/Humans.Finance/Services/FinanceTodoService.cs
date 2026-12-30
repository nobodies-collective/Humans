using System.Globalization;
using Humans.Audit.Contracts;
using Humans.Base.Extensions;
using Humans.Base.Helpers;
using Humans.Base.Interfaces;
using Humans.Expenses.Contracts;
using Humans.Finance.Contracts;
using Humans.Finance.Data;
using Humans.Finance.Domain;
using Humans.Finance.Models;
using Humans.Holded.Contracts;
using Humans.Store.Contracts;
using Humans.Stripe.Contracts;
using Microsoft.Extensions.Options;
using NodaTime;

namespace Humans.Finance.Services;

/// <summary>/Finance/ToDo, and the cash table /Finance shows: composed from the reads behind Pleo reconcile, Supplier
/// recon, Creditors, SEPA payouts and Store's camp invoicing. Mirrors only; the one thing it writes is its own list of
/// manual items.</summary>
internal sealed class FinanceTodoService(
    IOrgTimeZone orgTimeZone,
    IClock clock,
    FinanceOverviewService overview,
    PleoBooking pleo,
    IFinanceService finance,
    IStoreAccountingRead store,
    IFinanceAdminService financeAdmin,
    IExpenseReportService expenseReports,
    IStripeMirrorService stripe,
    IHoldedService holded,
    IOptions<SepaOptions> sepa,
    IFinanceRepository repo,
    IAuditLogService audit,
    FinanceCaller financeCaller) : IApplicationService
{
    internal const int MaxItemText = 200;
    private const string AuditSubjectType = "FinanceManualTodoItem";

    private LocalDate Today => clock.GetCurrentInstant().InZone(orgTimeZone.Zone).Date;

    /// <summary>The Stripe mirror's name for the account Store takes card payments on (<c>Stripe:MirrorAccounts</c>).</summary>
    private const string StoreStripeAccount = "Store";

    public async Task<FinanceTodoVm> GetAsync(CancellationToken ct = default)
    {
        var (sources, payments) = await ReadAsync(ct);
        var (rows, notShown, checks) = FinanceTodo.Build(sources);
        return new FinanceTodoVm(Today, orgTimeZone.Zone, sources.Cash, sources.Ledger,
            await holded.GetLedgerSyncedAtAsync(ct), rows, notShown, await GetManualItemsAsync(ct),
            ReceivedNotBooked(sources.Camps), checks, CampRefundLines(payments));
    }

    public async Task<FinancePayVm> GetPayAsync(CancellationToken ct = default) =>
        FinancePay.Build((await ReadAsync(ct)).Sources);

    /// <summary>The one read behind To do and Pay.</summary>
    private async Task<(FinanceTodoSources Sources, IReadOnlyList<AccountingPaymentDto> Payments)> ReadAsync(
        CancellationToken ct)
    {
        var today = Today;
        var ledger = await overview.GetCashAccountsAsync(ct);
        var pleoRecon = await pleo.GetReconcileAsync(ct);
        var suppliers = await overview.GetSupplierReconAsync(null, ct);
        var (transfers, pairingUnavailable, _, feedError, _) = await financeAdmin.GetSepaPayoutsAsync(ct: ct);
        var (creditors, _, creditorsUnavailable) = await finance.ListCreditorAccountsAsync(ct);
        // To do is "now": last year's orders can still be open.
        var camps = new List<AccountingCampInvoicingDto>();
        foreach (var year in new[] { today.Year - 1, today.Year })
            camps.AddRange(await store.GetCampInvoicingAsync(year, ct));
        var payments = await overview.GetStorePaymentsAsync(ct);

        var cash = ledger is null ? null
            : await BuildCashAsync(ledger, pleoRecon, suppliers, transfers, pairingUnavailable ?? feedError, camps, payments, ct);
        var sources = new FinanceTodoSources(
            cash, ledger, creditors, creditorsUnavailable,
            await finance.GetExpenseReconAsync(null, ct), suppliers, transfers,
            await expenseReports.GetReviewQueueAsync(ct), await finance.GetUnmatchedAsync(ct), camps, pleoRecon,
            // Holded's own mismatch list leaves archived accounts out and no sweep re-reads them: a row would never clear.
            // Never synced, every balance would read as zero.
            ledger is null ? [] : [.. FinanceOverviewService.LedgerDifferences(
                    await holded.GetAccountBalancesAsync(ct), (await holded.GetChartAsync(ct)).Where(a => !a.Archived))
                .Select(d => d.Account)]);
        return (sources, payments);
    }

    /// <summary>Bank lines Store records as money sent back to a camp, by line id.</summary>
    private static Dictionary<string, FinanceCampRefund> CampRefundLines(IEnumerable<AccountingPaymentDto> payments) =>
        payments.Where(p => p.AmountEur < 0m && p.ExternalRef is not null)
            .GroupBy(p => p.ExternalRef!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key,
                g => new FinanceCampRefund(g.First().OrderId, IbanFormatter.MaskAllIn(g.First().CounterpartyLabel)),
                StringComparer.Ordinal);

    /// <summary>Camp money already received on an invoiced order that Holded does not hold: it is in the cash and
    /// still in the camp's 430 account. Never more than the invoice, and nothing for an Open order, which has no
    /// receivable.</summary>
    internal static decimal ReceivedNotBooked(IEnumerable<AccountingCampInvoicingDto> camps) =>
        camps.Where(c => c.State != OrderState.Open)
            .Sum(c => Math.Min((c.UnbookedCardEur ?? 0m) + (c.UnbookedBankEur ?? 0m), c.TotalEur));

    private async Task<FinanceCashTable> BuildCashAsync(
        FinanceLedgerCardsVm ledger, PleoReconcileVm pleoRecon, SupplierReconVm suppliers,
        IReadOnlyList<SepaPayoutTransferRow> transfers, string? pairingUnavailable,
        IReadOnlyList<AccountingCampInvoicingDto> camps, IReadOnlyList<AccountingPaymentDto> payments,
        CancellationToken ct)
    {
        var bankAccount = string.IsNullOrWhiteSpace(sepa.Value.TreasuryAccountId) ? null : sepa.Value.TreasuryLedgerAccount;

        // A bank transfer Store recorded names its feed line; its order says whether Holded holds it yet.
        var unbookedBank = camps.Where(c => c.UnbookedBankEur is not (null or 0m)).Select(c => c.OrderId).ToHashSet();
        var campLines = LinesOf(unbookedBank);
        Dictionary<string, Guid> LinesOf(HashSet<Guid> orders) => payments
            .Where(p => p.ExternalRef is not null && orders.Contains(p.OrderId))
            .GroupBy(p => p.ExternalRef!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().OrderId, StringComparer.Ordinal);

        // Pairing matters only while a transfer is open.
        var splitUnread = suppliers.DocsSyncedAt is null ? "Holded's purchase documents have not been mirrored yet"
            : pairingUnavailable is not null && transfers.Any(t => !t.IsBooked && !t.IsWithdrawn) ? pairingUnavailable
            : null;
        var balance = bankAccount is { } own && suppliers.FeedUnavailable is null
            ? FinanceCash.BankBalance(
                (await holded.GetBankMovementsAsync(
                    sepa.Value.TreasuryAccountId, FinanceOverviewService.FeedStart, Today, ct)).Movements,
                await holded.GetLedgerLinesAsync(own, ct),
                (await holded.GetLedgerSyncedAtAsync(ct))?.InZone(orgTimeZone.Zone).Date,
                orgTimeZone.Zone)
            : null;

        // An open transfer's booking may have stopped half-way: what it posted is already on these accounts.
        var payoutLines = new List<HoldedLedgerLineInfo>();
        var openAccounts = transfers.Where(t => !t.IsBooked && !t.IsWithdrawn)
            .Select(t => t.SupplierAccountNum).ToHashSet();
        if (bankAccount is { } number && openAccounts.Count > 0)
            foreach (var account in openAccounts.Append(number))
                payoutLines.AddRange(await holded.GetLedgerLinesAsync(account, ct));

        var bank = new FinanceBankSources(
            suppliers.BankLines, transfers, pleoRecon.View.TopUps, campLines, suppliers.FeedUnavailable, splitUnread,
            LinesOf([.. camps.Where(c => c.UnbookedBankEur is null).Select(c => c.OrderId)]),
            payments.Select(p => p.ExternalRef).OfType<string>().ToHashSet(StringComparer.Ordinal),
            new FinancePayoutLedger(payoutLines, orgTimeZone.Zone), balance);

        var links = await repo.GetStripeLedgerLinksAsync(ct);
        var reserves = (await stripe.GetAccountActivityAsync(ct))
            .ToDictionary(a => a.AccountId, a => a.ReserveHeldEur, StringComparer.Ordinal);
        var storeIds = (await stripe.GetAccountsAsync(ct))
            .Where(a => string.Equals(a.Name, StoreStripeAccount, StringComparison.Ordinal))
            .Select(a => a.Id).ToHashSet(StringComparer.Ordinal);
        var storeAccount = links.Where(l => storeIds.Contains(l.Value)).Select(l => (int?)l.Key).Min();
        var campCards = camps.Where(c => c.UnbookedCardEur is not null)
            .Select(c => (c.OrderId, c.UnbookedCardEur!.Value)).ToList();

        return FinanceCash.Build(new FinanceCashSources(
            ledger, bankAccount, bank, pleoRecon.View.Spend, pleoRecon.View.TopUps,
            links.ToDictionary(l => l.Key, l => reserves.GetValueOrDefault(l.Value)), storeAccount, campCards,
            [.. camps.Where(c => c.UnbookedCardEur is null).Select(c => c.OrderId)]));
    }

    /// <summary>Open items, oldest first.</summary>
    private async Task<IReadOnlyList<ManualTodoItemVm>> GetManualItemsAsync(CancellationToken ct = default) =>
        [.. (await repo.GetOpenManualTodoItemsAsync(ct)).OrderBy(i => i.CreatedAt)
            .Select(i => new ManualTodoItemVm(i.Id, i.Text, i.Amount, i.CreatedAt))];

    /// <summary>Null on success, else why the item was refused.</summary>
    public async Task<string?> AddManualItemAsync(string text, decimal? amount, CancellationToken ct = default)
    {
        await financeCaller.RequireFinanceAdminAsync(ct);
        text = text.Trim();
        if (text.Length == 0) return "Write what is still open.";
        if (text.Length > MaxItemText)
            return $"Keep the item to {MaxItemText.ToString(CultureInfo.InvariantCulture)} characters; it has {text.Length.ToString(CultureInfo.InvariantCulture)}.";

        var row = new ManualTodoItem
        {
            Id = Guid.NewGuid(),
            Text = text,
            Amount = amount,
            CreatedAt = clock.GetCurrentInstant(),
        };
        await repo.AddManualTodoItemAsync(row, ct);
        await audit.LogAsync(FinanceAuditActions.FinanceManualTodoItemAdded, AuditSubjectType, row.Id,
            Describe("To-do item added", row));
        return null;
    }

    /// <summary>False when the item is unknown or already done.</summary>
    public async Task<bool> MarkManualItemDoneAsync(Guid id, CancellationToken ct = default)
    {
        await financeCaller.RequireFinanceAdminAsync(ct);
        var item = (await repo.GetOpenManualTodoItemsAsync(ct)).FirstOrDefault(i => i.Id == id);
        if (item is null || !await repo.MarkManualTodoItemDoneAsync(id, clock.GetCurrentInstant(), ct)) return false;
        await audit.LogAsync(FinanceAuditActions.FinanceManualTodoItemDone, AuditSubjectType, id,
            Describe("To-do item marked done", item));
        return true;
    }

    /// <summary>The text is typed freely, so an IBAN in it is masked.</summary>
    private static string Describe(string what, ManualTodoItem item)
    {
        var text = IbanFormatter.MaskAllIn(item.Text);
        return item.Amount is { } amount ? $"{what}: {text}, {amount.ToEuro()}" : $"{what}: {text}";
    }
}
