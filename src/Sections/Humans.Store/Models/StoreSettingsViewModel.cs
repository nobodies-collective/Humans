using Humans.Store.Services.Dtos;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Humans.Store.Models;

internal sealed class StoreSettingsViewModel
{
    public string? StripeGatewayTreasuryId { get; set; }
    [BindRequired]
    public decimal SimplifiedInvoiceThresholdEur { get; set; }

    /// <summary>Null when Holded can't be read.</summary>
    [BindNever]
    public IReadOnlyList<GatewayChoice>? Gateways { get; set; }

    /// <summary>A saved gateway Holded no longer lists: shown and flagged, never dropped.</summary>
    public bool IsGatewayMissing => StripeGatewayTreasuryId is { } saved && Gateways is { } known
        && known.All(g => !string.Equals(g.Id, saved, StringComparison.Ordinal));
}
