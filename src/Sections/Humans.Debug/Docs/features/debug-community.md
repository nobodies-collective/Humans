<!-- freshness:triggers
  src/Sections/Humans.Debug/Services/UserSetMembershipCalculator.cs
  src/Sections/Humans.Debug/ViewComponents/UserSetMembershipCardViewComponent.cs
-->
<!-- freshness:flag-on-change
  Who is counted in each community figure: review when the calculator changes.
-->

# Community figures

The Community card on `/Admin` shows Board and Admin how the community is doing, in counts only.

## User Story

As a Board member, I see how many people are active, on a team, holding a ticket or doing a shift, and how many we could still invite, so I know where to put effort. When the figures cannot be read, the card says so instead of showing a wrong number.

## Who is counted

| Figure | Counts |
|---|---|
| Everyone | Accounts that are not a test account, merged away or being deleted |
| Full users | Accounts with full access |
| Ticket, no profile yet | No names filled in, with a ticket held or bought for any event, or imported from the ticket vendor |
| Mailing list only | No names filled in, no ticket, imported from the mailing list |
| Unfinished signup | No names filled in, no ticket, not from the mailing list |
| Suspended or rejected | Suspended for missing consents or by an admin, or rejected |
| Volunteers | Active members on the Volunteers team |
| Team members | People on an active team that is not a system team |
| Known contacts | Accounts with an email address, imported ones included |
| Ticket holders | People with a ticket or an arrival for this event |
| Ticket buyers | People who paid more than zero on a paid order; they may have bought for others |
| People with shifts | A pending or confirmed shift for this event |
| People on tasks | Confirmed on a task for this event or for no event, unless it is cancelled |
| Said they aren't coming | Only the person's own declaration |
| No event signal | Known contacts without a ticket, arrival, purchase, shift or recorded absence |

- The overview chart always covers everyone, grouped by account type or by participation; each person is in exactly one slice.
- Participation goes by the first that fits: a shift or task, then a team, then a ticket. The target is a shift or a task for everyone.
- Event figures are hidden when there is no event or it is over.
- New accounts and orders cover four whole weeks, in UTC, ending yesterday.
- Counts can change afterwards, through merges, deletions and refunds.
