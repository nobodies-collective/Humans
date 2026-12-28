using System.Globalization;

namespace Humans.Store.Services.Dtos;

internal sealed record StoreSettingsDto(string? StripeGatewayTreasuryId, decimal SimplifiedInvoiceThresholdEur);

/// <summary>A Holded payment gateway: the setting stores <paramref name="Id"/>, people read <see cref="Label"/>.</summary>
internal sealed record GatewayChoice(string Id, string Name, int? LedgerAccountNum)
{
    public string Label => LedgerAccountNum is { } number
        ? string.Create(CultureInfo.InvariantCulture, $"{Name} ({number})")
        : Name;
}
