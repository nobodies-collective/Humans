using Humans.Base.Attributes;
using Humans.Base.Interfaces;
using Humans.Finance.Contracts;
using Humans.Finance.Models;
using NodaTime;

namespace Humans.Finance.Services;

/// <summary>Only Finance's own screens call this; the cross-section surface is <see cref="Contracts.IFinanceService"/>.</summary>
internal interface IFinanceAdminService : IApplicationService
{
    /// <summary>Every active-year budget category with its mapped, proposed or orphaned account, numbered from
    /// <paramref name="blockStart"/>.</summary>
    Task<HoldedProvisioningPlan> GetProvisioningPlanAsync(int blockStart, CancellationToken ct = default);

    /// <summary>Additive only.</summary>
    [ExternalWrite]
    Task<int> ProvisionAsync(int blockStart, bool addAll, CancellationToken ct = default);

    /// <summary>For a member who already has a contact in Holded before their first expense push. Refused when the
    /// member or the account is already linked: a link is made once.</summary>
    Task<CreditorLinkResult> SetCreditorContactAsync(
        Guid userId, int supplierAccountNum, CancellationToken ct = default);

    /// <summary>Admin only, for a link made by mistake. Refused once a payout file has paid the member on it.</summary>
    Task<CreditorLinkResult> ClearCreditorContactAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Nightly: carries a member's legal name or IBAN to a Holded contact that has none. A payout does the same
    /// first for the members it pays. A change is never carried: it waits for <see cref="ConfirmPayeeChangeAsync"/>.
    /// </summary>
    [ExternalWrite]
    Task SyncCreditorContactsAsync(CancellationToken ct = default);

    /// <summary>Members whose legal name or IBAN in Humans no longer matches their Holded contact. None is paid.
    /// </summary>
    Task<IReadOnlyList<FrozenPayee>> GetFrozenPayeesAsync(CancellationToken ct = default);

    /// <summary>Carries the member's changed details to their Holded contact. Refused unless
    /// <paramref name="seenChange"/> is still their <see cref="FrozenPayee.Change"/>.</summary>
    [ExternalWrite]
    Task<CreditorLinkResult> ConfirmPayeeChangeAsync(Guid userId, string seenChange, CancellationToken ct = default);

    /// <summary>Expense accounts created outside the budget map. Unordered.</summary>
    Task<IReadOnlyList<HoldedManagedAccountVm>> GetManagedAccountsAsync(CancellationToken ct = default);

    /// <summary>Read on every /Finance/Creditors load so the page says why payout is unavailable.</summary>
    SepaPayoutSettings GetSepaPayoutSettings();

    /// <summary>Runs every refusal <see cref="GenerateSepaPayoutAsync"/> would and makes no file: the confirmation page
    /// before one is generated. Like it, first carries a name or IBAN Holded has none of.</summary>
    [ExternalWrite]
    Task<SepaPayoutPreview> PreviewSepaPayoutAsync(
        IReadOnlyList<SepaPayoutSelection> selections, decimal maxPerTransfer, CancellationToken ct = default);

    /// <summary>All-or-nothing: any bad row refuses the whole generation. Nothing is stamped on a report or member:
    /// settlement closes through Holded and the next ledger sync. The caller has validated
    /// <paramref name="maxPerTransfer"/> is positive.</summary>
    [ExternalWrite]
    Task<SepaPayoutResult> GenerateSepaPayoutAsync(
        IReadOnlyList<SepaPayoutSelection> selections, decimal maxPerTransfer,
        CancellationToken ct = default);

    /// <summary>Pairs over Holded's bank-feed mirror as it stands (no Holded call); <c>BankFeedSyncedAt</c> is when
    /// it last synced. An unsynced mirror costs the candidates and the panel, not the page.
    /// <para><paramref name="toleranceDays"/> is how far a bank line may sit from its file's date: either side for a
    /// textless line (the date is half of what ties it), before only for a line naming the account. The same value
    /// rides every booking posted from the view, so the booking re-validates under the window the page paired
    /// under.</para></summary>
    Task<(IReadOnlyList<SepaPayoutTransferRow> Rows,
          string? UnavailableReason,
          IReadOnlyList<SepaBankMovementVm> UnmatchedMovements,
          string? BankFeedError,
          Instant? BankFeedSyncedAt)>
        GetSepaPayoutsAsync(int toleranceDays = DefaultSepaMatchToleranceDays, CancellationToken ct = default);

    /// <summary>Also the slack the sweep reads the feed back by.</summary>
    const int DefaultSepaMatchToleranceDays = 2;

    /// <summary>Re-validates the pairing, pays open documents oldest first (dated the bank line), settles any
    /// remainder as one journal entry, stamps the row and reconciles. A run Holded refuses mid-way is retryable and
    /// posts only the difference. <paramref name="actorUserId"/> is the finance admin who
    /// started the run, carried as data because the run is the system caller. No <c>CancellationToken</c> on purpose:
    /// a booking that has posted a payment must run to the end.</summary>
    [ExternalWrite]
    Task<SepaBookingResult> BookSepaTransferAsync(
        Guid transferId, string bankMovementId, Guid actorUserId,
        int toleranceDays = DefaultSepaMatchToleranceDays);

    /// <summary>The two-hourly sweep: refreshes the bank feed <c>/Finance/Sepa</c> pairs over, and retries the reconcile
    /// for every booked-but-unreconciled transfer. It never books one: only a finance admin's click does.</summary>
    [ExternalWrite]
    Task RunSepaBookingSweepAsync(CancellationToken ct = default);

    /// <summary>The line's amount must be the file's total, exactly. Only a finance admin's Process click.
    /// Every transfer is checked before any is posted; a refusal part-way leaves booked ones booked, and a rerun
    /// finishes. No <c>CancellationToken</c>, for the same reason.</summary>
    [ExternalWrite]
    Task<SepaBookingResult> BookSepaFileAsync(
        Guid fileId, string bankMovementId, Guid actorUserId,
        int toleranceDays = DefaultSepaMatchToleranceDays);

    /// <summary>For lines Sabadell booked one per transfer with no remittance text, matched on amount and date alone.
    /// Refuses the whole file unless every unbooked transfer has exactly one line. Only a finance admin's click; a
    /// refusal part-way leaves booked ones booked. No <c>CancellationToken</c>, for the same reason.</summary>
    [ExternalWrite]
    Task<SepaBookingResult> BookSepaFileMatchesAsync(
        Guid fileId, Guid actorUserId, int toleranceDays = DefaultSepaMatchToleranceDays);

    /// <summary>Flagged, never deleted. Refused once the row is booked, tied to a bank line or has posted a payment.
    /// Audits and tells the member.</summary>
    Task<SepaBookingResult> WithdrawSepaTransferAsync(Guid transferId, CancellationToken ct = default);

    /// <summary>Withdraws every live transfer of a file the bank rejected whole. Refused if any of them could not be
    /// withdrawn alone. Audits each transfer; emails nobody.</summary>
    Task<SepaBookingResult> CancelSepaFileAsync(Guid fileId, CancellationToken ct = default);

    Task<HoldedDuplicatesVm> GetHoldedDuplicatesAsync(CancellationToken ct = default);

    /// <summary>Recomputed when it runs: documents first, then contacts left empty, one audit entry per id, then a
    /// ledger sync. No <c>CancellationToken</c>: a run that has deleted one document finishes the rest.</summary>
    [ExternalWrite]
    Task<HoldedDuplicateApplyResult> RemoveHoldedDuplicatesAsync();
}
