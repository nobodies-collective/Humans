using Humans.Base.Interfaces;

namespace Humans.Calendar.Contracts;

/// <summary>
/// Implemented by sections that own dated things that belong on a person's calendar. A contributor reads only its
/// own section's tables.
/// </summary>
public interface ICalendarFeedContributor : IFanout
{
    /// <summary>
    /// Everything of this section's that this person sees, the things open to everyone included. Absolute instants:
    /// each section resolves its own wall-clock times. Must be read-only.
    /// </summary>
    Task<IReadOnlyList<CalendarFeedItem>> GetCalendarItemsForUserAsync(Guid userId, CancellationToken ct);
}
