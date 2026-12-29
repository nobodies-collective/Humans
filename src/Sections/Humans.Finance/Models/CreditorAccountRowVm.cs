namespace Humans.Finance.Models;

/// <summary>More than one member on an account is a clash, and the row shows it rather than picking a winner.</summary>
/// <remarks>
/// <list type="bullet">
/// <item><paramref name="Balance"/> is inverted for display (credit − debit, positive = owed to the member). Everything
/// else keeps Holded's Σdebit − Σcredit; the flip happens here and nowhere else.</item>
/// <item><paramref name="OpenDocs"/> is null (shown as "—") on unbound and colliding rows, when Holded's document
/// list could not be read, or when it left out the pending amount of one of the contact's documents.</item>
/// <item><paramref name="PendingPayoutFileName"/>: an unbooked, unwithdrawn transfer to this account; the row is not
/// payable again until it is booked or withdrawn.</item>
/// <item><paramref name="HasDuplicateDocuments"/> is null when the check could not run.</item>
/// <item><paramref name="Match"/> is null on rows that are not a single member's account with ledger lines.</item>
/// </list>
/// </remarks>
internal sealed record CreditorAccountRowVm(
    int SupplierAccountNum,
    string Name,
    decimal? Balance,
    IReadOnlyList<CreditorBindingVm> Bindings,
    string? IbanMasked = null,
    int? OpenDocs = null,
    string? PendingPayoutFileName = null,
    bool? HasDuplicateDocuments = false,
    CreditorMatchVm? Match = null,
    string? NotPayableReason = null)
{
    /// <summary>Needs an Admin to unlink all but the owner.</summary>
    public bool HasCollision => Bindings.Count > 1;

    public bool IsPayable => NotPayableReason is null;

    /// <summary>The masked IBAN keeps its first four characters, so the country survives masking.</summary>
    public string? IbanCountry => IbanMasked is { Length: >= 2 } iban ? iban[..2] : null;

    /// <summary>The country's domestic currency, informational only: the SEPA file always sends EUR.</summary>
    public string? IbanCurrency => Base.Helpers.IbanValidator.CurrencyOf(IbanMasked);

    /// <summary>Outside the EEA (or unknown), EU fee rules don't apply and the bank charges per transfer.</summary>
    public bool IbanOutsideEea => IbanCountry is not null && Base.Helpers.IbanValidator.IsEea(IbanMasked) != true;

    /// <summary>Unbound rows sort last: an admin sorting by member is looking for people, not gaps.</summary>
    public string MemberSortKey => Bindings.Count == 0
        ? "￿"
        : string.Join(", ", Bindings.Select(b => b.MemberName)).ToUpperInvariant();
}

/// <summary>A payout to the account is in a file not yet booked.</summary>
internal enum CreditorPayoutState { InFlight }

/// <summary>Where the account's IBAN is, when that costs money.</summary>
internal enum CreditorIbanZone { OutsideEea }

/// <summary>MemberName supports sorting and native confirmation prompts; visible names render UserId.</summary>
internal sealed record CreditorBindingVm(Guid UserId, string MemberName);

/// <summary>
/// <paramref name="Unresolved"/> is the members whose contact has no creditor account yet, or is missing from Holded's
/// list. <paramref name="SortBy"/> is "account" (default), "name", "balance", "opendocs" or
/// "member".
/// </summary>
internal sealed record CreditorsPageVm(
    IReadOnlyList<CreditorAccountRowVm> Accounts,
    IReadOnlyList<CreditorBindingVm> Unresolved,
    string SortBy,
    string SortDir,
    SepaPayoutSettings Sepa,
    int? ReconProblems = 0,
    int ReconWarnings = 0,
    string? UnavailableReason = null)
{
    /// <summary>Null when the expense reconciliation cannot be computed (the document mirror never synced).</summary>
    public bool ReconUnavailable => ReconProblems is null;

    /// <summary>Zero means the check ran and found nothing.</summary>
    public int DuplicateFlaggedAccounts => Accounts.Count(a => a.HasDuplicateDocuments == true);

    /// <summary>Contacts already in Holded that a member can be linked to.</summary>
    public IEnumerable<CreditorAccountRowVm> LinkableAccounts =>
        Accounts.Where(a => a.Bindings.Count == 0 && !string.IsNullOrWhiteSpace(a.Name)).OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase);

    /// <summary>Holded's document list was unreadable for at least one bound row.</summary>
    public bool DuplicateCheckUnavailable => Accounts.Any(a => a.HasDuplicateDocuments is null);
}

/// <summary>The failure message is shown as is.</summary>
internal sealed record CreditorLinkResult(string? ErrorMessage)
{
    public static CreditorLinkResult Success { get; } = new((string?)null);

    public static CreditorLinkResult Failure(string message) => new(message);
}
