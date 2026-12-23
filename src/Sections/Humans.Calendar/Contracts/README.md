# Contracts — the personal iCal feed and the shared event form

What other sections may use of Calendar. Everything in this folder is `public`; outside it only
`Section`, `CalendarResource` and the EF migrations are.

No type here exposes a calendar event: no other section reads one.

**The feeds.** A section that owns dated things implements `ICalendarFeedContributor` and returns
`CalendarFeedItem`s, for members' personal feeds, the community calendar, or both. An item with
`RecurrenceRule` and `RecurrenceTimezone` is a series: the personal feed writes one repeating
VEVENT with a zoned `DTSTART`, the community calendar expands it within the window.
`IICalFeedService` reads one member's items; the caller must already be allowed to see them.

**The shared create/edit form.** `ICalendarEventForm`, `CalendarEventForm` and `CalendarEventTimes`,
rendered by `Views/Shared/_CalendarEventForm.cshtml`. A section's own form view model implements the
interface, adds its extras around the partial, and resolves the posted fields with
`CalendarEventForm.Resolve`, which also checks the repeat rule, so no host accepts a rule Calendar
would refuse.
The Events guide keeps its own day-of-event form.

**Repeat rules.** `CalendarRecurrence` runs the community calendar's own expander for sections that
store their own repeating items, so a weekly 19:00 repeats identically everywhere.

**A folder, not a `.Contracts` leaf.** A leaf exists only where a cycle forces one. Contributors
reference Calendar; Calendar references none of them.
