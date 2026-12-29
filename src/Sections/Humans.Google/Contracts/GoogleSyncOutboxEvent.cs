using NodaTime;

namespace Humans.Google.Contracts;

/// <summary>A team membership change for Google to follow. <see cref="EventType"/> is a <see cref="GoogleSyncOutboxEventTypes"/> value.</summary>
public sealed record GoogleSyncOutboxEvent
{
    public required Guid Id { get; init; }
    public required string EventType { get; init; }
    public required Guid TeamId { get; init; }
    public required Guid UserId { get; init; }
    public required Instant OccurredAt { get; init; }

    /// <summary>Unique: a second event with the same key fails to save.</summary>
    public required string DeduplicationKey { get; init; }
}
