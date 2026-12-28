using Humans.Base.Extensions;
using NodaTime;

namespace Humans.Store.Services.Dtos;

/// <summary>What Stripe says beside what Humans holds, for one payment, refund or other movement.</summary>
internal enum StripeReconciliationStatus
{
    /// <summary>Both sides have it, settled.</summary>
    Recorded,
    /// <summary>Stripe has not finished with it: a bank debit not yet collected, or a refund still being sent.</summary>
    Pending,
    /// <summary>Stripe has it on a known order, but it is not recorded here.</summary>
    Missing,
    /// <summary>
    /// Stripe has it, but no order can hold it: no billable order, a refund of a payment that is not paid here, or a kind
    /// of movement Humans does not know.
    /// </summary>
    Unmatched,
    /// <summary>A checkout nobody paid (open or expired); informational.</summary>
    Unpaid,
    /// <summary>Failed here while Stripe says it went through.</summary>
    RecordedFailed,
    /// <summary>Recorded here, but Stripe moved no such money: reported for review, never auto-deleted.</summary>
    NotInStripe,
    /// <summary>Stripe has finished with it, but it is still Pending here.</summary>
    SettledInStripe,
    /// <summary>It failed or was canceled in Stripe but still counts here.</summary>
    FailedInStripe,
    /// <summary>Recorded with another amount, or on another order, than Stripe has it.</summary>
    Mismatch,
    /// <summary>A second record of a refund Stripe sent once.</summary>
    Duplicate,
    /// <summary>It failed in Stripe and does not count here: no money moved.</summary>
    Failed,
    /// <summary>A payout, a fee or another movement between Stripe and the association, which no order holds.</summary>
    StripeOnly,
}

internal enum StripeRowKind { Payment, Refund, Chargeback, Other }

/// <summary>
/// <paramref name="Reference"/> is the PaymentIntent id of a payment, otherwise the id of the refund, dispute or payout.
/// <paramref name="AmountEur"/> is signed and is what Humans recorded, or Stripe's amount when nothing is; null when
/// Stripe has it in another currency.
/// <paramref name="StripeAmountEur"/> is what Stripe moved for it: zero when it failed, was never paid or is not there.
/// </summary>
internal sealed record StripeReconciliationRow(
    StripeRowKind Kind,
    string? Reference,
    decimal? AmountEur,
    decimal StripeAmountEur,
    Instant? CreatedAt,
    Guid? OrderId,
    StripeReconciliationStatus Status)
{
    public string? OrderLabel { get; init; }

    /// <summary>For money sent back: the order whose payment it returns, which may not be the one it is recorded on.</summary>
    public Guid? StripeOrderId { get; init; }

    public string? StripeOrderLabel { get; init; }

    /// <summary>Stripe's words for a payment; always there on kind <see cref="StripeRowKind.Other"/>.</summary>
    public string? Description { get; init; }

    public bool RequiresReview => Status is not (StripeReconciliationStatus.Recorded or StripeReconciliationStatus.Pending
        or StripeReconciliationStatus.Unpaid or StripeReconciliationStatus.Failed or StripeReconciliationStatus.StripeOnly);

    /// <summary>Checking the order's refunds against Stripe would change this row.</summary>
    public bool NeedsRefundCheck => Kind == StripeRowKind.Refund
        && Status is StripeReconciliationStatus.Missing or StripeReconciliationStatus.SettledInStripe or StripeReconciliationStatus.FailedInStripe;
}

/// <summary>
/// <paramref name="StripeQueried"/> is false when Stripe's transactions couldn't be read: what Humans recorded is then
/// listed unchecked. <paramref name="CheckoutsQueried"/> is false when its checkouts couldn't be: unpaid ones are then
/// not listed, and an unrecorded payment can't be tied to its order.
/// </summary>
internal sealed record StripeReconciliationReport(
    bool WebhookConfigured,
    bool CheckoutsQueried,
    bool StripeQueried,
    IReadOnlyList<StripeReconciliationRow> Rows)
{
    public bool IsReconciled => StripeQueried && CheckoutsQueried && Rows.All(r => !r.RequiresReview);

    public int MissingCount => MissingPayments.Count();

    public decimal MissingTotalEur => MissingPayments.Sum(r => r.AmountEur ?? 0m);

    private IEnumerable<StripeReconciliationRow> MissingPayments =>
        Rows.Where(r => r.Kind == StripeRowKind.Payment && r.Status == StripeReconciliationStatus.Missing);
}

internal sealed record StripeReconciliationResult(int RecordedCount, decimal TotalEur);

/// <summary>
/// <paramref name="Refusal"/> is set when an order could not be checked, or a refund was left for a person to sort out. <paramref name="PendingCount"/> is how many of the
/// newly recorded refunds Stripe is still sending; <paramref name="SettledCount"/>, <paramref name="FailedCount"/> and
/// <paramref name="CanceledCount"/> count earlier-booked refunds that Stripe has since completed, failed or canceled.
/// </summary>
internal sealed record StripeRefundCheckResult(
    int RecordedCount, decimal TotalEur, int PendingCount, int SettledCount, int FailedCount, int CanceledCount,
    string? Refusal = null)
{
    public bool IsProblem => Refusal is not null || FailedCount + CanceledCount > 0;

    /// <summary>For the finance admin who pressed the button: plain English, exempt from localization.</summary>
    public string Message
    {
        get
        {
            var parts = new List<string>();
            if (Refusal is not null)
                parts.Add(Refusal);
            if (RecordedCount > 0)
                parts.Add($"Recorded {RecordedCount} Stripe refund(s) totalling {TotalEur.ToEuro()}"
                    + (PendingCount > 0 ? $", {PendingCount} still pending in Stripe." : "."));
            if (SettledCount > 0)
                parts.Add($"{SettledCount} pending refund(s) completed.");
            if (FailedCount > 0)
                parts.Add($"{FailedCount} refund(s) failed in Stripe and no longer count.");
            if (CanceledCount > 0)
                parts.Add($"{CanceledCount} refund(s) were canceled in Stripe and no longer count.");
            return parts.Count == 0 ? "No new Stripe refunds to record." : string.Join(' ', parts);
        }
    }

    public StripeRefundCheckResult Plus(StripeRefundCheckResult other) => new(
        RecordedCount + other.RecordedCount, TotalEur + other.TotalEur, PendingCount + other.PendingCount,
        SettledCount + other.SettledCount, FailedCount + other.FailedCount, CanceledCount + other.CanceledCount,
        Refusal is null || other.Refusal is null ? Refusal ?? other.Refusal : $"{Refusal} {other.Refusal}");
}
