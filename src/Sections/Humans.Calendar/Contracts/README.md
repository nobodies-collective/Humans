# Contracts — My calendar and the shared event form

What other sections may use of Calendar. Everything in this folder is `public`; outside it only
`Section`, `CalendarResource` and the EF migrations are.

No type here exposes a calendar event: no other section reads one.

**My calendar.** A section that owns dated things implements `ICalendarFeedContributor` and returns
the `CalendarFeedItem`s one member gets, public ones included. `Kinds` says why the member gets it, which
is the checkbox that hides it on the page. An item with `RecurrenceRule` and `RecurrenceTimezone`
repeats: the iCal feed writes one repeating VEVENT with a zoned `DTSTART`, the page expands it.
`IICalFeedService` reads one member's items; the caller must already be allowed to see them.

**The shared create/edit form.** `ICalendarEventForm`, `CalendarEventForm` and `CalendarEventTimes`,
rendered by `Views/Shared/_CalendarEventForm.cshtml`. A section's own form view model implements the
interface, adds its extras around the partial, and resolves the posted fields with
`CalendarEventForm.Resolve`, which also checks the repeat rule, so no host accepts a rule Calendar
would refuse.
The Events guide keeps its own day-of-event form.

**Repeat rules.** `CalendarRecurrence` runs Calendar's own expander for sections that
store their own repeating items, so a weekly 19:00 repeats identically everywhere, and
holds the six-month limit on new ones.

**A folder, not a `.Contracts` leaf.** A leaf exists only where a cycle forces one. Contributors
reference Calendar; Calendar references none of them.
