<!-- freshness:triggers
  src/Sections/Humans.YoungAdult/**
  tests/Humans.YoungAdult.Tests/**
-->
<!-- freshness:flag-on-change
  The age rule, who gets the grant, and that no birth date or ID name is kept.
-->

# YoungAdult

## Purpose

YoungAdult gives members under 26 a cheaper ticket. A member shows their ID and a selfie to Didit, an outside checking service, and when the age fits they get a grant that makes the lower price appear when they buy.

**What good looks like.** A member knows within minutes whether they qualify, and if not, why. Nobody sees their ID or birth date in Humans. Only the right person gets the price.

**Deliberate choices.** The check is automatic, so no volunteer judges anybody's papers. Humans keeps the outcome and nothing that was read from the ID. A failed check can be repeated as often as the member likes. The upper age limit counts on the day of the check, so somebody who turns 26 later still has the grant.

**Out of scope.** Reading the ID (Didit). Keeping the grant, its audit entry and the notice to the member (Grants). What the price is (Tickets).

## Invariants

- **YoungAdult-1.** A member must be at least 18 on the day the gates open.
- **YoungAdult-8.** A member must be under 26 on the day of the check, in the association's time zone.
- **YoungAdult-2.** The birth date and the name on the ID are never stored, logged or passed on.
- **YoungAdult-3.** A member qualifies only when the name on the ID matches their legal name in Humans.
- **YoungAdult-4.** A check counts only for the member who started it.
- **YoungAdult-5.** Humans accepts the check result from Didit itself. The browser does not decide it.
- **YoungAdult-6.** The check is offered only while the young adult program is open for an event, and only to a member who does not have its grant yet.
- **YoungAdult-7.** A fault in this section never stops anybody from buying a ticket.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Active member | Checks their own age, as often as they like |
| Grants Admin, Admin | Open and close the young adult program, in Grants |

## Negative Access Rules

- A member **cannot** use somebody else's check to get the price.
- Signed-out visitors and accounts that are not active yet **cannot** start a check.
- An Admin **cannot** see a member's ID or birth date in Humans, because neither is here.

## Concepts

- **Young adult grant**: the grant that unlocks the price. It belongs to the one open Grants program with source key `young-adult`.
- **Check**: one visit to Didit with an ID and a selfie.

## Triggers

- A passed check gives the member the grant. Grants audits it and tells them by email and in Humans.

## Architecture

**Owning services:** `YoungAdultService`
**Owned tables:** none; the grant, with Didit's session id, is Grants', which also exports and erases it
**Caching:** none

It has no public interface. It fills Tickets' banner on `/Tickets/Buy`. Its routes are `/YoungAdult/Start` (goes to Didit) and `/YoungAdult/Result` (Didit's return, which can be reloaded while Didit is still looking).

What the code does on purpose, and a change could easily break:

- **The return address carries a status, and it is ignored.** Anybody can type one.
- **Somebody born on 29 February** has their birthday on 28 February in other years.
- **A mismatch in name is told by Didit.** The name on the ID never reaches Humans.

## Reference

- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which other sections it uses
- [The young adult price](features/young-adult-price.md): the member's steps and what Didit keeps
- [Didit](../../Humans.Didit/Docs/Didit.md) and [Grants](../../Humans.Grants/Docs/Grants.md)
