namespace Humans.Calendar.Contracts;

/// <summary>
/// Why an item is on someone's calendar. One item can have several reasons, and shows while any of their checkboxes is
/// ticked. <see cref="Assembly"/> has no checkbox.
/// </summary>
[Flags]
public enum CalendarItemKinds
{
    None = 0,
    Public = 1,
    Teams = 2,
    Workgroups = 4,

    /// <summary>The person's own shifts and favourites.</summary>
    Personal = 8,

    Assembly = 16,
}
