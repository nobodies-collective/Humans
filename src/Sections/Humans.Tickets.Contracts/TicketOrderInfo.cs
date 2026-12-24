using NodaTime;

namespace Humans.Tickets.Contracts;

/// <summary>A gate scan keeps <paramref name="Status"/> at Valid: test <paramref name="CheckedInAt"/> for check-in.</summary>
public sealed record TicketAttendeeInfo(
    Guid Id,
    string? AttendeeName,
    string? AttendeeEmail,
    string? TicketTypeName,
    TicketAttendeeStatus Status,
    Guid? MatchedUserId,
    string? Barcode = null,
    string? TransferredToName = null,
    Instant? TransferredAt = null,
    Instant? CheckedInAt = null);

/// <summary>
/// <paramref name="FeeTax"/> (VAT on Stripe's fees) is null on orders enriched before that bucket was captured.
/// <paramref name="IsCheckout"/> marks an order Humans' own checkout took (2027 on): its
/// <paramref name="TotalAmount"/> is net of refunds and chargebacks, and its attendees are the issued tickets (Valid while
/// held, Void once resold or voided).
/// <paramref name="EventSettingsId"/> is the Settings event the order bought into; null only when no event matches a
/// historical order.
/// </summary>
public sealed record TicketOrderInfo(
    Guid Id,
    string? BuyerEmail,
    decimal TotalAmount,
    TicketPaymentStatus PaymentStatus,
    Guid? EventSettingsId,
    Instant PurchasedAt,
    Guid? MatchedUserId,
    bool IsCurrentEvent,
    IReadOnlyList<TicketAttendeeInfo> Attendees,
    decimal? StripeFee = null,
    decimal? ApplicationFee = null,
    decimal? FeeTax = null,
    bool IsCheckout = false)
{
    /// <summary>
    /// A null <paramref name="eventSettingsId"/> matches no order.
    /// With <paramref name="paidOnly"/>, only paid orders count toward revenue and ticketing actuals.
    /// </summary>
    public bool IsForEvent(Guid? eventSettingsId, bool paidOnly = false) =>
        (!paidOnly || PaymentStatus == TicketPaymentStatus.Paid)
        && eventSettingsId is not null
        && EventSettingsId == eventSettingsId;
}
