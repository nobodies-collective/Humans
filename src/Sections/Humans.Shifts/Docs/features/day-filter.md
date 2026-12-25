<!-- freshness:triggers
  src/Sections/Humans.Shifts/Controllers/ShiftsController.cs
  src/Sections/Humans.Shifts/Models/ShiftBrowsePageBuilder.cs
  src/Sections/Humans.Shifts/Views/Shifts/Index.cshtml
-->
<!-- freshness:flag-on-change
  The single-day browse control, its openings-first presentation or the My days default changed.
-->

# Day Filter

Volunteers use the day dropdown on `/Shifts` to find work on a day they are free (nobodies-collective/Humans#889). The page starts with the days they marked as available on `/Shifts/Mine` (nobodies-collective/Humans#253).

## User Stories

### US-Day.1: Filter the Browse Page to One Day
Pick a labeled calendar day, refresh or bookmark the result, and combine it with department and tag choices. Choose All Days to return to browsing without a single-day selection.

### US-Day.2: Openings-First Ordering When a Day Is Selected
See the rotas with the most openings first. Fully booked rotas remain available at the bottom, so volunteers can still inspect their signups.

### US-Day.3: Start With My Days
See only shifts on the days I marked as available, and switch to All dates to see the rest. With no days marked, see every date and a link to mark them.

## Functional Contract

- My days is the default once a human has marked a day. Picking a day or dates wins over it; phases, department and tags narrow within it. All dates stays on while other filters change.
- The department pies count the same days as the list.
- The shifts suggested on the home page are on those days too. With none open there, none are suggested.
- A chosen day overrides the phase and date-range filters, and combines with department and tag choices.
- Rotas are ranked by open places instead of urgency, in one list without department grouping.
- The dropdown lists every day that has a shift the viewer may browse. Other filters do not shorten it.

The page's access and visibility rules are in [Shifts invariants](../Shifts.md#invariants).

## Related Features

- [Shift Management](shift-management.md)
- [Department Coverage Pies](department-coverage-pies.md)
