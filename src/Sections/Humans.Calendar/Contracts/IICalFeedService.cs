using Humans.Base.Interfaces;

namespace Humans.Calendar.Contracts;

public interface IICalFeedService : IOrchestrator
{
    /// <summary>
    /// Everything on this person's calendar. A repeating item comes once, as its first date. No token check: callers are
    /// already authorized.
    /// </summary>
    Task<IReadOnlyList<CalendarFeedItem>> GetFeedItemsAsync(Guid userId, CancellationToken ct = default);
}
