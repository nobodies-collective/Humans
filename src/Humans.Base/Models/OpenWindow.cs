using Humans.Base.Enums;
using NodaTime;

namespace Humans.Base.Models;

/// <summary>
/// When something is open: optional dates, and an admin's override that beats them until an admin clears it. The one
/// place that decides open or closed; a section stores it inline in its own settings row.
/// </summary>
/// <param name="OpensAt">Null: open from the start.</param>
/// <param name="ClosesAt">The first instant it is closed again. Null: it never closes by date.</param>
/// <param name="Override">Null follows the dates; true forces open, false forces closed.</param>
public sealed record OpenWindow(Instant? OpensAt = null, Instant? ClosesAt = null, bool? Override = null)
{
    public bool IsOpenAt(Instant now) =>
        Override ?? ((OpensAt is not { } opens || now >= opens) && (ClosesAt is not { } closes || now < closes));

    public OpenState StateAt(Instant now) => IsOpenAt(now) ? OpenState.Open : OpenState.Closed;
}
