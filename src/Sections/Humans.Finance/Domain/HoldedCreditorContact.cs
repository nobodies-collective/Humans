using Humans.Finance.Contracts;
using Humans.Holded.Contracts;
using NodaTime;

namespace Humans.Finance.Domain;

/// <summary>Which Holded account a member is. One per member, made once: on their first expense push, or by a finance
/// admin before it.</summary>
internal sealed class HoldedCreditorContact
{
    public Guid Id { get; init; }

    /// <summary>Unique.</summary>
    public Guid UserId { get; set; }

    /// <summary>The member's account, e.g. 40000004. Saved once and never changed: the contact is the one Holded has on
    /// it. Null only until Holded numbers a new contact, which it does with the first expense.</summary>
    public int? SupplierAccountNum { get; set; }

    /// <summary>The contact when the link was made. Names it only until there is an account number.</summary>
    public string HoldedContactId { get; set; } = "";

    public bool IsOn(HoldedContactDto contact) => SupplierAccountNum is { } num
        ? contact.SupplierAccountNum == num
        : string.Equals(contact.Id, HoldedContactId, StringComparison.Ordinal);

    /// <summary>Null when Holded has no contact on the account, or more than one.</summary>
    public HoldedContactDto? ContactIn(IEnumerable<HoldedContactDto> contacts) =>
        contacts.Where(IsOn).Take(2).ToList() is [var only] ? only : null;

    public CreditorContactSource Source { get; set; }

    public Instant CreatedAt { get; init; }
    public Instant UpdatedAt { get; set; }
}
