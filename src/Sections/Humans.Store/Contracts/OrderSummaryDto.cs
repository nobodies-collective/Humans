using Humans.Store.Domain;

namespace Humans.Store.Contracts;

internal sealed record OrderSummaryDto(
    Guid OrderId,
    OrderCounterpartyType CounterpartyType,
    string CounterpartyName,
    OrderState State,
    decimal TotalDueEur,
    decimal PaymentsTotalEur,
    decimal BalanceEur)
{
    /// <summary>Null until the invoice is issued.</summary>
    public InvoiceBookingState? Booking { get; init; }
}
