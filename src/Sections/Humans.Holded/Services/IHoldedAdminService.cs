using Humans.Base.Interfaces;
using Humans.Holded.Models;

namespace Humans.Holded.Services;

internal interface IHoldedAdminService : IApplicationService
{
    /// <summary>The mirror's state and the stored usage reading. Holded is asked only for its bank accounts' names,
    /// once an hour, or once a minute while that fails.</summary>
    Task<HoldedSummary> GetSummaryAsync(CancellationToken ct = default);

    /// <summary>One GET /usage into the stored reading. False when Holded failed; the failure is on the reading.</summary>
    Task<bool> RefreshUsageAsync(CancellationToken ct = default);

    /// <summary>Purchase documents, contacts, the ledger, then every bank feed already copied, each isolated so one
    /// failure does not skip the others. <paramref name="full"/> reads the ledger and the feeds from inception, not
    /// just their recent part and the bank lines still open. Caller cancellation still propagates.</summary>
    Task<HoldedSyncNowResult> SyncNowAsync(bool full = false, CancellationToken ct = default);

    Task<IReadOnlyList<HoldedMonthlyCalls>> GetCallsByMonthAsync(CancellationToken ct = default);

    Task<HoldedAccountsPage> GetAccountsPageAsync(HoldedAccountsFilter filter, CancellationToken ct = default);

    /// <summary>The chart by Holded's own account id, which is how a purchase document names its account.</summary>
    Task<IReadOnlyDictionary<string, HoldedAccountLabel>> GetAccountsByIdAsync(CancellationToken ct = default);

    /// <summary>Null when the number is neither in the chart cache nor on a cached line.</summary>
    Task<HoldedAccountStatement?> GetAccountStatementAsync(int number, CancellationToken ct = default);

    /// <summary>Null when no cached line carries this entry number.</summary>
    Task<HoldedEntry?> GetEntryViewAsync(int entryNumber, CancellationToken ct = default);
}
