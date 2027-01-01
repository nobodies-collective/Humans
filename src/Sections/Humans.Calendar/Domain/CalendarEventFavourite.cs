namespace Humans.Calendar.Domain;

/// <summary>A member's own pick of a calendar event, every date of it. Deleted on unfavourite.</summary>
internal sealed class CalendarEventFavourite
{
    public Guid UserId { get; init; }
    public Guid EventId { get; init; }
    public CalendarEvent Event { get; init; } = null!;
}
