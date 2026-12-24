using NodaTime;

namespace Humans.Users.Domain;

/// <summary>
/// A legal name change waiting for approval, at most one per person. Deleted once settled; the audit log is the history.
/// </summary>
internal sealed class LegalNameRequest
{
    public const int NameMaxLength = 100;

    /// <summary>New for every request, so an approval can only be for the name the reviewer saw.</summary>
    public Guid Id { get; init; }

    public Guid UserId { get; init; }

    public string FirstName { get; init; } = string.Empty;

    public string LastName { get; init; } = string.Empty;

    public Instant CreatedAt { get; init; }
}
