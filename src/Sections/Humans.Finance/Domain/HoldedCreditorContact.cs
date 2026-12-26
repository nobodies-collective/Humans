using Humans.Finance.Contracts;
using NodaTime;

namespace Humans.Finance.Domain;

/// <summary>Which Holded contact a member is. One per member, made once: on their first expense push, or by a finance
/// admin before it. Everything else about the contact, its account number included, is read from Holded.</summary>
internal sealed class HoldedCreditorContact
{
    public Guid Id { get; init; }

    /// <summary>Unique.</summary>
    public Guid UserId { get; set; }

    public string HoldedContactId { get; set; } = "";

    public CreditorContactSource Source { get; set; }

    public Instant CreatedAt { get; init; }
    public Instant UpdatedAt { get; set; }
}
