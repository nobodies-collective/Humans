<!-- freshness:triggers
  src/Sections/Humans.Campaigns/**
  src/Sections/Humans.Email/Services/OutboxEmailService.cs
  src/Sections/Humans.Email/Services/UnsubscribeService.cs
  src/Sections/Humans.Email/Controllers/GuestAccountController.cs
-->
<!-- freshness:flag-on-change
  Campaign lifecycle, code import/grant rules, wave email triggers, and unsubscribe handling — review when Campaign service/entities/controller change.
-->

# Campaigns

## Purpose

Campaigns hands out individual codes, such as presale or discount codes, to the humans who should have them, and lets each of them find their code again later.

**What good looks like.** An Admin loads the codes, writes one message, picks a team and sends. Every member of that team gets one code and nobody gets two. A member who lost the email finds their code on their own profile. A problem with one email never costs anybody their code.

**Deliberate choices.** Codes go out in waves, one team at a time, so a small group can go first. The code belongs to the member as soon as it is assigned, whether or not the email arrives. Code emails cannot be turned off, because each one carries something that was given to that member. A wave without enough codes sends nothing, so nobody is left out by accident.

**Out of scope.** Selling tickets and making the discounts work (Tickets), delivering email (Email), and newsletters and promotion (MailerLite).

## Invariants

- **Campaigns-3.** A code is given to at most one human, and a human holds at most one code per campaign.
- **Campaigns-5.** If there are not enough free codes for everyone in a wave, nothing is sent.
- **Campaigns-6.** A failed email never takes a code away from a member.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Admin | Everything: create, edit, activate and complete campaigns, import and generate codes, send waves, send a code again |
| Tickets Admin | View a campaign, generate discount codes |
| Board | View a campaign |
| Users Admin, Board, Admin | See every code a member holds, on that member's admin page |
| Any member | See their own codes from Active and Completed campaigns on their own profile |

## Concepts

- **Campaign**: one set of codes with the message that goes with them.
- **Code**: one value to hand out, imported from a file or generated through Tickets.
- **Grant**: which human holds which code.
- **Wave**: one sending to one team.

## Triggers

None.

## Architecture

**Owning services:** `CampaignService`
**Owned tables:** `campaigns`, `campaign_codes`, `campaign_grants`
**Caching:** none.

| Public interface | For |
|---|---|
| `ICampaignService` | Who holds which code and whether it was redeemed (Tickets) |

What the code does on purpose, and a change could easily break:

- **The grant is saved before the email is queued**, one member at a time, so an interrupted wave leaves nobody with an email and no code.
- **Codes are generated through Tickets**, never by asking the ticket vendor here.
- **An answer from the vendor without a usable code fails the whole generation**, so a partial set is never imported.
- **A code file is at most 1 MB.** A CSV has one column and no header; a text file has one code per line, commas included.
- **`{{Code}}` and `{{Name}}` are filled in after the Markdown is read.** This is what keeps names and codes literal.
- **A deleted grant does not free its code.** The code is marked spent, because somebody already received it.
- **A grant does not know whether its email arrived.** The outbox does.
- **Old campaign unsubscribe links turn off Marketing**, not campaign mail. Email handles them.

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [use cases](features/Campaigns-feature.md)
