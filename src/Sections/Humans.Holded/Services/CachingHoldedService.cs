using Humans.Base.Caching;
using Humans.Base.Interfaces.Caching;
using Humans.Holded.Contracts;
using Humans.Holded.Models;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.Holded.Services;

/// <summary>
/// Holds what Finance's pages read from the mirror many times each: every account's ledger lines once asked for, and
/// one snapshot of the balances, the chart, the purchase documents, the contacts and when the ledger last synced.
/// Only a sync changes those rows. Every sync clears the snapshot when it ends, failed or not, and a ledger sync
/// clears the lines too; a read during a sync can be held until that clear. Bank movements, sales documents and the
/// section's own pages read the mirror tables.
/// </summary>
internal sealed class CachingHoldedService(
    IServiceScopeFactory scopeFactory,
    ILogger<CachingHoldedService> logger)
    : TrackedCache<int, IReadOnlyList<HoldedLedgerLineInfo>>("Holded.LedgerLines", warmOnStartup: false, logger),
      IHoldedService, IHoldedAdminService
{
    public const string InnerServiceKey = "holded-inner";

    private readonly MirrorCache _mirror = new(scopeFactory, logger);

    public ICacheStats MirrorCacheStats => _mirror;

    public bool IsConfigured
    {
        get
        {
            using var scope = scopeFactory.CreateScope();
            return scope.ServiceProvider.GetRequiredKeyedService<IHoldedService>(InnerServiceKey).IsConfigured;
        }
    }

    public async Task<IReadOnlyList<HoldedLedgerLineInfo>> GetLedgerLinesAsync(
        int accountNum, CancellationToken ct = default) =>
        (await GetAsync(accountNum, ct))!;

    protected override async ValueTask<IReadOnlyList<HoldedLedgerLineInfo>?> LoadRowAsync(int key, CancellationToken ct) =>
        await WithInnerAsync(inner => inner.GetLedgerLinesAsync(key, ct));

    public async Task<Instant?> GetLedgerSyncedAtAsync(CancellationToken ct = default) =>
        (await _mirror.GetAsync(ct)).LedgerSyncedAt;

    public async Task<IReadOnlyDictionary<int, decimal>> GetAccountBalancesAsync(CancellationToken ct = default) =>
        (await _mirror.GetAsync(ct)).Balances;

    public async Task<IReadOnlyList<HoldedChartAccountInfo>> GetChartAsync(CancellationToken ct = default) =>
        (await _mirror.GetAsync(ct)).Chart;

    public async Task<HoldedPurchaseDocMirror> GetPurchaseDocumentsAsync(CancellationToken ct = default) =>
        (await _mirror.GetAsync(ct)).PurchaseDocs;

    public async Task<HoldedContactMirror> GetContactsAsync(CancellationToken ct = default) =>
        (await _mirror.GetAsync(ct)).Contacts;

    public Task<bool> SyncLedgerAsync(bool full = false, CancellationToken ct = default) =>
        SyncAsync(inner => inner.SyncLedgerAsync(full, ct), ledger: true);

    public Task<bool> SyncAccountLedgerAsync(int accountNum, CancellationToken ct = default) =>
        SyncAsync(inner => inner.SyncAccountLedgerAsync(accountNum, ct), ledger: true);

    public async Task<HoldedSyncNowResult> SyncNowAsync(bool full = false, CancellationToken ct = default)
    {
        try
        {
            return await WithAdminAsync(inner => inner.SyncNowAsync(full, ct));
        }
        finally
        {
            Clear();
            _mirror.Clear();
        }
    }

    public async Task SyncChartAsync(CancellationToken ct = default) =>
        await SyncAsync(async inner => { await inner.SyncChartAsync(ct); return true; });

    public Task<bool> SyncPurchaseDocumentsAsync(CancellationToken ct = default) =>
        SyncAsync(inner => inner.SyncPurchaseDocumentsAsync(ct));

    public async Task SyncPurchaseDocumentNotesAsync(
        IReadOnlyCollection<string> documentIds, CancellationToken ct = default) =>
        await SyncAsync(async inner => { await inner.SyncPurchaseDocumentNotesAsync(documentIds, ct); return true; });

    public Task<bool> SyncContactsAsync(CancellationToken ct = default) =>
        SyncAsync(inner => inner.SyncContactsAsync(ct));

    public Task<HoldedSalesDocumentDto> GetSalesDocumentAsync(
        HoldedSalesDocumentKind kind, string documentId, CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.GetSalesDocumentAsync(kind, documentId, ct));

    public Task<byte[]> GetSalesDocumentPdfAsync(
        HoldedSalesDocumentKind kind, string documentId, CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.GetSalesDocumentPdfAsync(kind, documentId, ct));

    public Task<HoldedBankMovementMirror> GetBankMovementsAsync(
        string treasuryAccountId, LocalDate from, LocalDate to, CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.GetBankMovementsAsync(treasuryAccountId, from, to, ct));

    public Task<bool> SyncBankMovementsAsync(
        string treasuryAccountId, LocalDate from, LocalDate to, IReadOnlySet<string>? skipUnreadableDateIds = null,
        CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.SyncBankMovementsAsync(treasuryAccountId, from, to, skipUnreadableDateIds, ct));

    public Task<IReadOnlyList<HoldedTreasuryAccountInfo>?> GetTreasuryAccountsAsync(CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.GetTreasuryAccountsAsync(ct));

    public Task<HoldedSummary> GetSummaryAsync(CancellationToken ct = default) =>
        WithAdminAsync(inner => inner.GetSummaryAsync(ct));

    public Task<bool> RefreshUsageAsync(CancellationToken ct = default) =>
        WithAdminAsync(inner => inner.RefreshUsageAsync(ct));

    public Task<IReadOnlyList<HoldedMonthlyCalls>> GetCallsByMonthAsync(CancellationToken ct = default) =>
        WithAdminAsync(inner => inner.GetCallsByMonthAsync(ct));

    public Task<HoldedAccountsPage> GetAccountsPageAsync(HoldedAccountsFilter filter, CancellationToken ct = default) =>
        WithAdminAsync(inner => inner.GetAccountsPageAsync(filter, ct));

    public Task<IReadOnlyDictionary<string, HoldedAccountLabel>> GetAccountsByIdAsync(CancellationToken ct = default) =>
        WithAdminAsync(inner => inner.GetAccountsByIdAsync(ct));

    public Task<HoldedAccountStatement?> GetAccountStatementAsync(int number, CancellationToken ct = default) =>
        WithAdminAsync(inner => inner.GetAccountStatementAsync(number, ct));

    public Task<HoldedEntry?> GetEntryViewAsync(int entryNumber, CancellationToken ct = default) =>
        WithAdminAsync(inner => inner.GetEntryViewAsync(entryNumber, ct));

    private async Task<bool> SyncAsync(Func<IHoldedService, Task<bool>> sync, bool ledger = false)
    {
        try
        {
            return await WithInnerAsync(sync);
        }
        finally
        {
            if (ledger) Clear();
            _mirror.Clear();
        }
    }

    private async Task<T> WithInnerAsync<T>(Func<IHoldedService, Task<T>> work)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredKeyedService<IHoldedService>(InnerServiceKey));
    }

    private async Task<T> WithAdminAsync<T>(Func<IHoldedAdminService, Task<T>> work)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredKeyedService<IHoldedAdminService>(InnerServiceKey));
    }

    private sealed record Mirror(
        IReadOnlyDictionary<int, decimal> Balances,
        IReadOnlyList<HoldedChartAccountInfo> Chart,
        Instant? LedgerSyncedAt,
        HoldedPurchaseDocMirror PurchaseDocs,
        HoldedContactMirror Contacts);

    private sealed class MirrorCache(IServiceScopeFactory scopeFactory, ILogger logger)
        : TrackedCache<byte, Mirror>("Holded.Mirror", warmOnStartup: false, logger)
    {
        public async Task<Mirror> GetAsync(CancellationToken ct) => (await GetAsync(0, ct))!;

        protected override async ValueTask<Mirror?> LoadRowAsync(byte key, CancellationToken ct)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var inner = scope.ServiceProvider.GetRequiredKeyedService<IHoldedService>(InnerServiceKey);
            return new Mirror(
                await inner.GetAccountBalancesAsync(ct),
                await inner.GetChartAsync(ct),
                await inner.GetLedgerSyncedAtAsync(ct),
                await inner.GetPurchaseDocumentsAsync(ct),
                await inner.GetContactsAsync(ct));
        }
    }
}
