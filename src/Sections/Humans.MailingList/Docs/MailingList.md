<!-- freshness:triggers
  src/Sections/Humans.MailingList/**
-->
<!-- freshness:flag-on-change
  Audience membership rules, the universal Marketing opt-out and pending-deletion exclusions, stable audience keys,
  segmentation counting rules and the AdminOnly gate.
-->

# Mailing List

## Purpose

Mailing List decides who belongs on which mailing list. It works out groups of humans, such as ticket holders without a shift, that an outside mailing service can write to. It also shows Admins how many accounts have a profile, a ticket, both or neither.

**What good looks like.** A newsletter reaches the people it is meant for and nobody who asked to be left alone. A list is right each time it is sent out, without anyone keeping it up by hand.

**Deliberate choices.** The rules live here and not with the mailing service, so changing service does not change who is on a list. Nobody can add or remove a person from a list by hand; what the person did and chose decides it.

**Out of scope.** Sending lists to the mailing service (MailerLite), people's message preferences and our own emails (Email), and announcements inside Humans.

## Invariants

- **MailingList-1.** Someone who opted out of marketing messages is on no list, whatever the list is for.
- **MailingList-2.** Someone who asked for their account to be deleted is on no list while they wait.
- **MailingList-3.** The two marketing lists hold only people who opted in, never people who did not choose.
- **MailingList-7.** The ticket and shift lists are only for messages about the current event, never for promotion.
- **MailingList-4.** A ticket list includes people matched as the attendee of a valid or used ticket for this event.
- **MailingList-8.** Buying a ticket for someone else does not put the buyer on a ticket list.
- **MailingList-5.** A shift counts for a list while the signup is pending or confirmed, not when it was refused, bailed, cancelled or missed.
- **MailingList-6.** The Admin overview of accounts counts each account once.
- **MailingList-9.** In the Admin overview of accounts, buying a ticket counts as having one, just like holding one.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Admin | See the overview of accounts by profile and ticket, for all time or one year of ticket purchases |

## Negative Access Rules

- The Board, a Users Admin and every other role besides Admin **cannot** open the overview.

## Concepts

- **Audience**: one list, defined by a rule:

  | Audience | Who |
  |---|---|
  | `has-ticket` | Ticket holders of the current event |
  | `ticket-no-shifts` | Those of them without a shift |
  | `has-shift` | People with a shift |
  | `has-shift-setup`, `has-shift-event`, `has-shift-strike` | People with a shift in that period |
  | `marketing` | People who opted in to marketing |
  | `marketing-no-ticket` | Those of them without a ticket |

- **Provider**: the section that copies audiences to an outside mailing service. MailerLite is the only one.

## Triggers

None. Audiences are worked out when MailerLite asks for them.

## Architecture

**Owning services:** `MailingListService` (audiences), `AudienceSegmentationService` (the overview at `/MailingList/Admin/Audience`)
**Owned tables:** None: orchestrator over Users, Tickets, Shifts and Email.
**Caching:** none; the sections it reads already answer from memory.

| Public interface | For |
|---|---|
| `IMailingListService` | MailerLite: the audiences and who is in each |

What the code does on purpose, and a change could easily break:

- **An audience's key can never change.** The provider remembers its lists by it.
- **The opt-out and deletion rules are applied in one place**, `AudienceBase`, after each audience has worked out its people. A new audience must build on it.

## Reference

- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service reads which other sections
