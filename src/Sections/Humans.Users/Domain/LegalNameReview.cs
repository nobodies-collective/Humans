using NodaTime;

namespace Humans.Users.Domain;

/// <summary>
/// A legal name waiting on somebody, at most one per person: a change they asked for, or a fix a reviewer asked them
/// for. Deleted once settled; the audit log is the history.
/// </summary>
internal sealed class LegalNameReview
{
    public const int NameMaxLength = 100;

    /// <summary>New for every request, so an approval can only be for the name the reviewer saw.</summary>
    public Guid Id { get; init; }

    public Guid UserId { get; init; }

    /// <summary>True when a reviewer asked for the fix. The name is unlocked while this row exists.</summary>
    public bool FixAsked { get; init; }

    /// <summary>The name asked for; when <see cref="FixAsked"/>, the name that needs fixing.</summary>
    public string FirstName { get; init; } = string.Empty;

    /// <inheritdoc cref="FirstName"/>
    public string LastName { get; init; } = string.Empty;

    public Instant CreatedAt { get; init; }
}
