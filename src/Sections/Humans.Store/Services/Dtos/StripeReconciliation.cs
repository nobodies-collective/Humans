using Humans.Base.Extensions;
using NodaTime;

namespace Humans.Store.Services.Dtos;

/// <summary>What Stripe says beside what Humans holds, for a checkout payment or a refund.</summary>
internal enum StripeReconciliationStatus
{
    /// <summary>Recorded as Paid locally.</summary>
    Recorded,
    /// <summary>
    /// Recorded but still Pending locally. For a payment Stripe confirmed the money and the settlement webhook hasn't
    /// landed: not counted toward the balance, so don't read it as accounted for. For a refund Stripe is still sending it,
    /// also when it was entered by hand as Paid.
    /// </summary>
    RecordedPending,
    /// <summary>Stripe has it on a known order, but it is not recorded here.</summary>
    Missing,
    /// <summary>
    /// No resolvable billable order (missing metadata, deleted order, or Team order), or a refund of a payment that is
    /// not paid here.
    /// </summary>
    Unmatched,
    /// <summary>A checkout nobody paid (open, expired or async-pending); informational.</summary>
    Unpaid,
    /// <summary>Failed locally while Stripe says it went through: a conflicting terminal outcome needing review.</summary>
    RecordedFailed,
    /// <summary>Recorded here, unknown to Stripe: reported for review, never auto-deleted.</summary>
    NotInStripe,
    /// <summary>A refund Stripe has completed that is still Pending locally: nothing re-checks it until someone does.</summary>
    SettledInStripe,
    /// <summary>A refund that failed or was canceled in Stripe but still counts locally.</summary>
    FailedInStripe,
    /// <summary>A refund recorded with another amount, or on another order, than Stripe has it.</summary>
    Mismatch,
    /// <summary>A refund that failed on both sides; no money moved.</summary>
    Failed,
}

/// <summary>
/// <paramref name="Reference"/> is the PaymentIntent id of a payment or the refund id of a refund.
/// <paramref name="AmountEur"/> is signed: a refund is negative.
/// </summary>
internal sealed record StripeReconciliationRow(
    bool IsRefund,
    string? Reference,
    decimal? AmountEur,
    Instant? CreatedAt,
    Guid? OrderId,
    string? OrderLabel,
    StripeReconciliationStatus Status)
{
    /// <summary>A pending refund is normal while Stripe is still sending it; a pending payment Stripe calls paid is not.</summary>
    public bool RequiresReview => Status switch
    {
        StripeReconciliationStatus.Recorded or StripeReconciliationStatus.Unpaid or StripeReconciliationStatus.Failed => false,
        StripeReconciliationStatus.RecordedPending => !IsRefund,
        _ => true,
    };

    /// <summary>Checking the order's refunds against Stripe would change this row.</summary>
    public bool NeedsRefundCheck => IsRefund && Status is StripeReconciliationStatus.Missing
        or StripeReconciliationStatus.SettledInStripe or StripeReconciliationStatus.FailedInStripe;

    /// <summary>Stripe took or sent this money.</summary>
    public bool MovedInStripe => Status is not (StripeReconciliationStatus.Unpaid or StripeReconciliationStatus.NotInStripe
        or StripeReconciliationStatus.FailedInStripe or StripeReconciliationStatus.Failed);
}

/// <summary>
/// <paramref name="StripeQueried"/> is false when Stripe's checkouts couldn't be read (key unset or missing read scope),
/// and then no payment is listed. <paramref name="RefundsQueried"/> is false when its refunds couldn't be: the recorded
/// ones are then listed as Humans holds them, unchecked.
/// </summary>
internal sealed record StripeReconciliationReport(
    bool WebhookConfigured,
    bool CheckoutConfigured,
    bool StripeQueried,
    bool RefundsQueried,
    IReadOnlyList<StripeReconciliationRow> Rows)
{
    public bool IsReconciled => StripeQueried && RefundsQueried && Rows.All(r => !r.RequiresReview);

    public int MissingCount => MissingPayments.Count();

    public decimal MissingTotalEur => MissingPayments.Sum(r => r.AmountEur ?? 0m);

    private IEnumerable<StripeReconciliationRow> MissingPayments =>
        Rows.Where(r => !r.IsRefund && r.Status == StripeReconciliationStatus.Missing);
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
