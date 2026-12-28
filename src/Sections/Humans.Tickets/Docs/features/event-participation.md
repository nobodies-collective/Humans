<!-- freshness:triggers
  src/Sections/Humans.Tickets/Services/EventParticipationService.cs
  src/Sections/Humans.Tickets/Data/EventParticipationRepository.cs
  src/Sections/Humans.Tickets/Services/Checkout/TicketHolderParticipation.cs
  src/Sections/Humans.Tickets/ViewComponents/OnsiteChipViewComponent.cs
  src/Sections/Humans.Tickets/ViewComponents/MemberTicketStatusViewComponent.cs
-->
<!-- freshness:flag-on-change
  Participation declarations, checkout and attendance transitions, onsite display or historical import changed.
-->

# Event Participation Tracking

Tickets records each human's participation by event so members can declare non-attendance, operators can distinguish ticket holders from arrivals, and the system can avoid chasing people who are not coming.

## Member and Operator Journeys

### Declare non-attendance
Use the dashboard ticket card's declaration action when offered, or undo a previous declaration. An already recorded attendance receives refusal feedback rather than being overwritten.

### Follow ticket and attendance state
Holding a ticket bought through Humans establishes Ticketed participation; gate admissions establish Attended and the arrival time. A purchase can supersede an earlier non-attendance declaration, while losing the last held ticket can clear the checkout-derived Ticketed record. A mistaken gate admission has its explicit undo path.

### Review outstanding tickets and arrivals
Operators inspect Who Hasn't Bought without including declared non-attendees. Members see their own Onsite since chip inside ticket holdings; authorized ticket readers can inspect it on another human's profile.

### Import historical participation
An Admin picks an event, reviews its parsed CSV participation rows and explicitly confirms the backfill. Changed rows receive per-member audits.

## Rules

- `Attended` is permanent. Only the gate's undo of a mistaken admission turns it back to `Ticketed` and clears the arrival. An arrival time is never overwritten, only filled when missing.
- A held ticket (valid or offered) replaces `NotAttending`. Losing the last one clears only a `Ticketed` record that came from a ticket, never a declaration, an attendance or an import.
- A member declares and undoes only their own `NotAttending`, for the active event. Neither works while there is no active event.
- The import is for Admin only. It never overwrites `Attended`, and a preview writes nothing.
- "Onsite since" shows to the member, and to people who may read tickets, only while their record for the active event is `Attended` with an arrival time.
- On a merge the higher status wins (`Attended`, `Ticketed`, `NoShow`, `NotAttending`) and the surviving account keeps its arrival time, or takes the other's if it has none.
- Participation is in the member's data export and is kept when they are erased.

Fields: [data model](../data-model.md#eventparticipation). Event dates come from Settings.
