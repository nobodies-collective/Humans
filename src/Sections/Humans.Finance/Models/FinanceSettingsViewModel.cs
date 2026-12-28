using System.Globalization;

namespace Humans.Finance.Models;

/// <summary>One row per 441 ledger account /Finance shows or already linked; <see cref="StripeAccounts"/> are the ones the Stripe mirror
/// holds a balance for.</summary>
internal sealed record FinanceSettingsViewModel(
    IReadOnlyList<FinanceStripeLinkRow> Rows, IReadOnlyList<FinanceChoice> StripeAccounts,
    FinancePicker PleoContact, FinancePicker PleoTreasury);

internal sealed record FinanceStripeLinkRow(int Index, int LedgerAccountNum, string LedgerAccountName, string? StripeAccountId);

internal sealed record FinanceStripeLinkInput(int LedgerAccountNum, string? StripeAccountId);

/// <summary>An outside system's record, picked by name and stored by id.</summary>
internal sealed record FinanceChoice(string Id, string Name, int? Account = null)
{
    public string Label => Account is { } number ? string.Create(CultureInfo.InvariantCulture, $"{Name} ({number})") : Name;
}

/// <summary><paramref name="Choices"/> is null when Holded's list can't be read: the saved value is then kept, not
/// offered for change.</summary>
internal sealed record FinancePicker(string Field, string Label, string? Saved, IReadOnlyList<FinanceChoice>? Choices)
{
    public FinanceChoice? Selected => Choices?.FirstOrDefault(c => string.Equals(c.Id, Saved, StringComparison.Ordinal));

    /// <summary>A saved record that is no longer a choice: shown and flagged, never dropped.</summary>
    public bool IsMissing => Saved is not null && Choices is not null && Selected is null;
}
