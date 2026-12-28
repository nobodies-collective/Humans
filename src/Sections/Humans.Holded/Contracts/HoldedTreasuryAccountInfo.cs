namespace Humans.Holded.Contracts;

/// <summary>One active bank or payment-gateway account in Holded. <paramref name="Id"/> is what the payment and
/// bank-feed members take as the treasury. <paramref name="LedgerAccountNum"/> is null when Holded leaves it out:
/// its published API doesn't promise it.</summary>
public sealed record HoldedTreasuryAccountInfo(string Id, string Name, bool IsGateway, int? LedgerAccountNum);
