using Humans.Google.Contracts;
using Humans.Google.Domain;

namespace Humans.Google.Services;

internal sealed class GoogleSyncOutboxService(IGoogleSyncOutboxRepository repository)
    : IGoogleSyncOutboxService
{
    public Task AddAsync(GoogleSyncOutboxEvent outboxEvent, CancellationToken cancellationToken = default) =>
        repository.AddAsync(ToEntry(outboxEvent), cancellationToken);

    public Task AddRangeAsync(
        IReadOnlyCollection<GoogleSyncOutboxEvent> outboxEvents,
        CancellationToken cancellationToken = default) =>
        repository.AddRangeAsync([.. outboxEvents.Select(ToEntry)], cancellationToken);

    private static GoogleSyncOutboxEntry ToEntry(GoogleSyncOutboxEvent outboxEvent) => new()
    {
        Id = outboxEvent.Id,
        EventType = outboxEvent.EventType,
        TeamId = outboxEvent.TeamId,
        UserId = outboxEvent.UserId,
        OccurredAt = outboxEvent.OccurredAt,
        DeduplicationKey = outboxEvent.DeduplicationKey,
    };
}
