using Humans.Google.Domain;
using NodaTime;
using Humans.Base.Interfaces.Repositories;

namespace Humans.Google.Data;

/// <summary>
/// Callers needing atomicity with another section's write wrap both repository calls in an ambient transaction.
/// </summary>
internal interface IGoogleSyncOutboxRepository : IRepository
{
    Task AddAsync(GoogleSyncOutboxEntry outboxEvent, CancellationToken ct = default);

    Task AddRangeAsync(
        IReadOnlyCollection<GoogleSyncOutboxEntry> outboxEvents,
        CancellationToken ct = default);

    Task<int> CountPendingAsync(CancellationToken ct = default);

    Task<IReadOnlyList<GoogleSyncOutboxEntry>> GetRecentAsync(
        int take, CancellationToken ct = default);

    /// <summary>Pending events, oldest first. Detached: change them through the Mark and Increment methods.</summary>
    Task<IReadOnlyList<GoogleSyncOutboxEntry>> GetProcessingBatchAsync(
        int batchSize, int maxRetryCount, CancellationToken ct = default);

    /// <summary>GDPR Art. 15: every event about these ids, processed or not, newest first.</summary>
    Task<IReadOnlyList<GoogleSyncOutboxEntry>> GetByUserIdsAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken ct = default);

    /// <summary>GDPR Art. 17: every event about this person, processed or not.</summary>
    Task DeleteForUserAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Also clears <c>LastError</c>. No-op if the row is missing.</summary>
    Task MarkProcessedAsync(Guid id, Instant processedAt, CancellationToken ct = default);

    /// <summary>
    /// For errors a retry cannot fix, such as Google 400/403/404. <paramref name="lastError"/> is truncated to the
    /// column width.
    /// </summary>
    Task MarkPermanentlyFailedAsync(
        Guid id, Instant processedAt, string lastError, CancellationToken ct = default);

    Task<OutboxRequeue> RequeueAsync(Guid id, CancellationToken ct = default);

    Task<int> RequeueAllFailedAsync(CancellationToken ct = default);

    /// <summary>
    /// Once <c>RetryCount</c> reaches <paramref name="maxRetryCount"/>, also fails the event permanently so it
    /// leaves the queue. Returns <c>(false, 0)</c> if the row is missing.
    /// </summary>
    Task<(bool ExhaustedRetries, int RetryCount)> IncrementRetryAsync(
        Guid id,
        Instant processedAt,
        string lastError,
        int maxRetryCount,
        CancellationToken ct = default);
}

internal enum OutboxRequeue
{
    Requeued,
    NotFound,
    NotFailed,
}
