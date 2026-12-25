<!-- freshness:triggers
  src/Sections/Humans.Google/**
  src/Sections/Humans.Google/Contracts/**
-->
<!-- freshness:flag-on-change
  Google account, resource-management or recipient journeys described below.
-->

# Google Group Membership Sync

Group membership follows the rosters supplied by its owning sections. [Google's invariants](../Google.md#invariants) own who is owed access and what happens when two sections claim one group. Retries and refusals are below.

## Use Cases

- A team member or camp/workgroup role holder gains or loses group membership after the owning section saves the roster change. Google failures retry independently of that application write.
- An Admin previews all group differences, then executes a bulk or individual repair under the configured group sync mode.
- An operator investigates a refused address in the sync log. Repeated hourly attempts skip that address for that group, while another reconciliation can try it again.
- An operator investigates conflicting owners of a group key. Sync leaves the group unchanged until the ownership collision is resolved, rather than choosing a roster that could remove another owner's members.

## Retries and refusals

- A failed group is retried after 15 minutes, up to five times. Retries are held in memory, so a restart drops them and the next scheduled pass takes over.
- One group's failure does not stop the others.
- When Google refuses a member's address, sync logs it and carries on with the other members. It schedules no retry.
- The hourly pass skips an address whose latest add to that group was refused. Every other pass tries it again.
- A refusal already logged for the same group and address does not fail the daily run again. A new refusal does.

[Google resource integration](google-integration.md) covers linking and the operator dashboard; [removal notifications](google-removal-notifications.md) covers the affected recipient's experience.
