using Humans.Base.Interfaces;
using Humans.Budget.Contracts;
using Humans.Finance.Data;
using Humans.Finance.Domain;
using Humans.Finance.Models;
using Humans.Holded.Contracts;
using Humans.Pleo.Contracts;
using Humans.Store.Contracts;
using NodaTime;

namespace Humans.Finance.Services;

/// <summary>Loads the reads for <see cref="SpendingTree"/>. Mirrors only; writes nothing.</summary>
internal sealed class SpendingService(
    IOrgTimeZone orgTimeZone,
    IClock clock,
    IHoldedService holded,
    Service finance,
    IBudgetService budget,
    IStoreAccountingRead store,
    IPleoService pleo,
    PleoBooking pleoBooking,
    IFinanceRepository repo,
    ILogger<SpendingService> logger) : IApplicationService
{
    /// <summary><paramref name="year"/> defaults to this year in the org zone.</summary>
    public async Task<SpendingVm> GetAsync(int? year, CancellationToken ct = default)
    {
        var current = clock.GetCurrentInstant().InZone(orgTimeZone.Zone).Year;
        var y = year ?? current;
        var synced = await holded.GetLedgerSyncedAtAsync(ct);

        var ledger = await ReadAsync("the ledger", () => GetLedgerAsync(synced, ct));
        var docs = await ReadAsync("purchase documents", async () =>
        {
            var (mirror, attributed) = await finance.AttributedDocsAsync(ct);
            return mirror.LastSyncAt is null ? null : attributed;
        });
        var storeLines = await ReadAsync("Store orders", () => store.GetOrderLinesAsync(y, ct));
        // Without a Pleo sweep nothing is listed, and without the ledger booked spend cannot be told from unbooked.
        var cardReady = await ReadAsync("card spend", async () =>
            synced is null || await pleo.GetWalletBalanceAsync(ct) is null
                ? null : await pleoBooking.GetReadyAsync(ct));

        var map = await repo.GetCategoryMapAsync(ct);

        return SpendingTree.Build(new SpendingSources(
            ledger,
            await holded.GetChartAsync(ct),
            await LoadBudgetYearsAsync(budget, map, ct),
            map,
            await repo.GetManagedAccountsAsync(ct),
            docs,
            storeLines,
            cardReady), y, current, orgTimeZone.Zone);
    }

    /// <summary>The active year, then every other year a mapped category belongs to. Budget publishes no list of years,
    /// so each is reached through one of its categories: two reads a year.</summary>
    internal static async Task<IReadOnlyList<BudgetYearDetail>> LoadBudgetYearsAsync(
        IBudgetService budget, IReadOnlyList<HoldedCategoryMap> map, CancellationToken ct = default)
    {
        var years = new List<BudgetYearDetail>();
        var loaded = new HashSet<Guid>();
        void Keep(BudgetYearDetail year)
        {
            years.Add(year);
            loaded.UnionWith(year.Groups.SelectMany(g => g.Categories).Select(c => c.Id));
        }

        if (await budget.GetActiveYearAsync(ct) is { } active) Keep(active);
        foreach (var id in map.Select(m => m.BudgetCategoryId))
        {
            // A category deleted since it was mapped reads as null.
            if (loaded.Contains(id) || (await budget.GetCategoryByIdAsync(id, ct))?.BudgetGroup is not { } group) continue;
            if (await budget.GetYearByIdAsync(group.BudgetYearId, ct) is { } year) Keep(year);
        }

        return years;
    }

    /// <summary>Every posted line, loaded as the statements load it: null when never synced, empty, or caught in the
    /// middle of a sweep.</summary>
    private async Task<IReadOnlyList<HoldedLedgerLineInfo>?> GetLedgerAsync(Instant? synced, CancellationToken ct)
    {
        if (synced is null) return null;
        var balances = await holded.GetAccountBalancesAsync(ct);
        if (balances.Count == 0) return null;
        var lines = new List<HoldedLedgerLineInfo>();
        foreach (var (number, balance) in balances)
        {
            var account = await holded.GetLedgerLinesAsync(number, ct);
            if (account.Count == 0 || account.Sum(l => l.Debit - l.Credit) != balance) return null;
            lines.AddRange(account);
        }
        return synced == await holded.GetLedgerSyncedAtAsync(ct) ? lines : null;
    }

    /// <summary>One source that fails leaves its column unreadable, not the page.</summary>
    private async Task<T?> ReadAsync<T>(string source, Func<Task<T>> read) where T : class?
    {
        try
        {
            return await read();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Spending could not read {Source}", source);
            return null;
        }
    }
}
