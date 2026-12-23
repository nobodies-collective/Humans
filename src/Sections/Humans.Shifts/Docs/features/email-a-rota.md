<!-- freshness:triggers
  src/Sections/Humans.Shifts/Services/RotaCoordinatorMessageService.cs
  src/Sections/Humans.Shifts/Services/ShiftsEmails.cs
  src/Sections/Humans.Shifts/Services/TeamRotasAudienceFilter.cs
  src/Sections/Humans.Shifts/Controllers/ShiftAdminController.cs
  src/Sections/Humans.Shifts/Section.cs
  src/Sections/Humans.Shifts/Models/EmailRotaViewModel.cs
  src/Sections/Humans.Shifts/Models/EmailTeamRotasViewModel.cs
  src/Sections/Humans.Shifts/Views/ShiftAdmin/EmailRota.cshtml
  src/Sections/Humans.Shifts/Views/ShiftAdmin/EmailTeamRotas.cshtml
-->
<!-- freshness:flag-on-change
  Coordinator message audience, compose journey, personalization or dispatch rules changed.
-->

# Email a Rota

Coordinators send schedule clarifications, venue changes or thanks without assembling recipient lists by hand. Each recipient gets a separate message with their own shift context.

Source: [nobodies-collective/Humans#732](https://github.com/nobodies-collective/Humans/issues/732).

## User Stories

### US-732.1: Coordinator emails everyone on a rota
Open Email a rota from the department's shift-management page, inspect the recipient list and compose a Markdown message. Preview or send the draft to yourself through the shared composer before dispatch. Leave Include shifts selected for operational context, or clear it for a message that needs no schedule list.

### US-732.2: Recipients see exactly their own shifts
Receive the coordinator's message in the preferred supported language, with only the recipient's matching commitments when the shift section is included. Reply directly to the sending coordinator.

### US-732.3: Coordinator thanks everyone who worked the department
Use `/Teams/{slug}/Shifts/Email` to expand from upcoming rotas to the whole active event, choose Build/Event/Strike, and review the refreshed audience before sending. Keep the draft while changing that selection; omit shifts for a department-wide thank-you.

## Functional Contract

[Shifts invariants](../Shifts.md#invariants) owns who may send, who receives, and what a recipient sees. Its [triggers](../Shifts.md#triggers) own the audit entry, and the pages are listed under [routes](../routing.md).

- "Upcoming rotas only" is the default. It keeps a rota while at least one of its shifts has not ended, and ignores the phase boxes.
- With "upcoming" cleared, the phase boxes choose rotas by their period. An All rota matches any chosen phase.
- If the selection changed since the last preview, sending shows the new recipients instead. The preview is not a frozen list: a signup made after it still counts.
- A message is 1 to 4000 characters.
- With Include shifts cleared, the email has no shift section at all.
- One failed recipient does not stop the others. The send is reported as failed only when every request failed.
- The audit entry keeps the first 120 characters of the message. If writing it fails after emails were requested, the send still counts as successful, because retrying would email people twice.

[Email's composition contract](../../../Humans.Email/Docs/Email.md#concepts) owns the shared composer's preview/self-send behavior, large-audience confirmation, sanitized Markdown and delivery infrastructure. A self-send tests the draft through that shared path; it is not a recipient-specific rota-email preview.

## Related Features

- [Shift Management](shift-management.md)
- [Coordinator Roles](coordinator-roles.md)
