<!-- freshness:triggers
  src/Sections/Humans.Shifts/Services/ShiftManagementService.cs
  src/Sections/Humans.Shifts/Models/ShiftBrowsePageBuilder.cs
  src/Sections/Humans.Shifts/Views/Shifts/Index.cshtml
  src/Sections/Humans.Shifts/Views/Shifts/_DepartmentCoveragePieRow.cshtml
-->
<!-- freshness:flag-on-change
  Coverage calculations, department rollup or browse filter interaction changed.
-->

# Department Coverage Pies

The pies above `/Shifts` help volunteers find departments that need more help within the selected date window.

## User Stories

### US-Pie.1: See Each Department's Fill at a Glance
Compare departments' filled and requested volunteer hours, with counts available in the tooltip and accessible label. Dismiss the filter hint even when browser storage is unavailable.

### US-Pie.2: Filter Browse by Clicking a Pie
Select a department by clicking its pie; click it again to clear that choice. Keep the current date window while narrowing the rota list.

### US-Pie.3: Promoted Sub-Teams Get Their Own Pie
Find a promoted sub-team beside its parent and select it independently. Ordinary sub-team work contributes to its department instead.

## Functional Contract

- Each top-level department and each promoted sub-team has its own pie. An ordinary sub-team counts towards its parent.
- Choosing a department shows its own rotas and those of its ordinary sub-teams, never those of its promoted sub-teams.
- Hidden rotas and admin-only shifts never count, whoever is looking.
- Requested hours are shift hours times the shift's maximum. Filled hours are shift hours times confirmed humans, capped at that maximum. Pending requests do not count.
- A department with no requested hours has no pie.
- The pies follow the chosen date window or day. Department and tag choices do not change them.

[Shifts invariants](../Shifts.md#invariants) owns who sees hidden work and how many hours an all-day shift counts.

## Related Features

- [Shift Management](shift-management.md)
- [Day Filter](day-filter.md)
