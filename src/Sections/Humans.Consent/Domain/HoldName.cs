using NodaTime;

namespace Humans.Consent.Domain;

/// <summary>A name an Admin wants reviewers to look at twice. Admin-only: it may name a real person.</summary>
internal sealed class HoldName
{
    internal const int MaxNameLength = 256;
    internal const int MaxNoteLength = 1000;

    public Guid Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string? Note { get; init; }

    public Instant AddedAt { get; init; }
}
