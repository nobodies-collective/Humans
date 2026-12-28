using NodaTime;

namespace Humans.Store.Domain;

internal sealed class Payment
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public decimal AmountEur { get; set; }

    /// <summary>Stored as text. Nullable only because it was added beside a since-dropped int column.</summary>
    public PaymentMethod? MethodName { get; set; }

    /// <summary>
    /// <see cref="PaymentStatus.Paid"/> counts toward the order balance, and so does a <see cref="PaymentStatus.Pending"/>
    /// refund (negative amount): money on its way out is already owed to nobody.
    /// </summary>
    public PaymentStatus Status { get; set; } = PaymentStatus.Paid;

    /// <summary>The product whose deposit a <see cref="PaymentMethod.DepositReturn"/> returns: a kept deposit is income on
    /// that product's revenue account. Null on every other method, and on deposit returns recorded before it was
    /// asked for, which cover all of their order's deposits.</summary>
    public Guid? ProductId { get; set; }

    public string? StripePaymentIntentId { get; set; }
    public string? ExternalRef { get; set; }

    public bool IsStripeRefund => MethodName == PaymentMethod.Refund && IsStripeRefundId(ExternalRef);

    /// <summary>A refund sent from the Stripe dashboard: <c>re_</c>, or <c>pyr_</c> when the payment was not by card.</summary>
    public static bool IsStripeRefundId(string? reference) =>
        reference?.StartsWith("re_", StringComparison.Ordinal) == true
        || reference?.StartsWith("pyr_", StringComparison.Ordinal) == true;

    public bool IsStripeDispute => MethodName == PaymentMethod.Refund && IsStripeDisputeId(ExternalRef);

    /// <summary>A chargeback: the payer's bank took the money back. Recorded as a refund under Stripe's dispute id.</summary>
    public static bool IsStripeDisputeId(string? reference) =>
        reference?.StartsWith("du_", StringComparison.Ordinal) == true
        || reference?.StartsWith("dp_", StringComparison.Ordinal) == true;

    /// <summary>A Stripe refund, or a refund entered under the id of the payment it returns.</summary>
    public bool CitesStripe => IsStripeRefund
        || (MethodName == PaymentMethod.Refund && ExternalRef?.StartsWith("pi_", StringComparison.Ordinal) == true);

    public Instant ReceivedAt { get; set; }
    public Guid? RecordedByUserId { get; set; }
    public string? Notes { get; set; }

    public Order? Order { get; set; }
}
