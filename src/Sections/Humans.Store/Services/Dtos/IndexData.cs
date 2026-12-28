using Humans.Store.Contracts;

namespace Humans.Store.Services.Dtos;

internal sealed record IndexData(
    int Year,
    IReadOnlyList<ProductDto> Catalog,
    IReadOnlyList<CounterpartyOrders> Counterparties)
{
    /// <summary>The active event's name; null before one exists.</summary>
    public string? EventName { get; init; }

    /// <summary>The caller reads every counterparty's orders, not just their own.</summary>
    public bool ReadsAllOrders { get; init; }

    /// <summary>
    /// The order that is all the Store holds for the caller, so a list of it says nothing. Null for whoever reads all
    /// orders, and while another counterparty of theirs could still start one.
    /// </summary>
    public Guid? OnlyOrderId => !ReadsAllOrders && Counterparties is [{ Orders: [var order] }] ? order.Id : null;
}

internal sealed record CounterpartyOrders(
    OrderCounterpartyType CounterpartyType,
    Guid CounterpartyId,
    string DisplayName,
    IReadOnlyList<OrderDto> Orders);

internal sealed record OrderPageData(
    OrderDto Order,
    IReadOnlyList<ProductDto> Catalog,
    bool CanEdit,
    bool CanPay,
    bool IsStripeConfigured);
