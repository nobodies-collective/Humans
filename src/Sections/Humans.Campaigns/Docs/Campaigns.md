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

- **Campaigns-1.** A campaign goes from Draft to Active to Completed, and never back.
- **Campaigns-13.** A campaign without a code cannot become Active.
- **Campaigns-2.** Codes are sent only while the campaign is Active.
- **Campaigns-3.** A code is given to at most one human, ever.
- **Campaigns-14.** A human holds at most one code per campaign, counting accounts merged into theirs.
- **Campaigns-4.** A wave goes only to the members of one team who have no code from the campaign yet.
- **Campaigns-15.** A wave gives no code to members whose account is unavailable or who have no email address.
- **Campaigns-5.** If there are not enough free codes for everyone in a wave, nothing is sent.
- **Campaigns-6.** A member keeps the code they were given, even if the email with it failed.
- **Campaigns-16.** A failed email never stops the rest of its wave.
- **Campaigns-17.** After a wave, the Admin is told how many emails failed.
- **Campaigns-7.** Sending again to a member sends the same code, never a new one.
- **Campaigns-8.** Code emails are always sent and have no unsubscribe link.
- **Campaigns-9.** Discount codes can be generated only while the campaign is a Draft.
- **Campaigns-18.** A discount is a whole percentage from 0 to 100, or an amount of zero euros or more in whole cents.
- **Campaigns-10.** A code import is refused as a whole if any line is invalid or any code is longer than 200 characters.
- **Campaigns-19.** A code import skips codes that are already in the campaign.
- **Campaigns-11.** A recorded redemption date is never changed or cleared; it disappears only with its grant.
- **Campaigns-12.** In a code email, the member's name and the code appear exactly as they are, so they can never add a link, an image or formatting.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Admin | Everything: create, edit, activate and complete campaigns, import and generate codes, send waves, send a code again |
| Tickets Admin | View a campaign, generate discount codes |
| Board | View a campaign |
| Users Admin, Board, Admin | See every code a member holds, on that member's admin page |
| Any member | See their own codes from Active and Completed campaigns on their own profile |

## Negative Access Rules

- Tickets Admin **cannot** create, edit, activate or complete a campaign, import codes or send anything.
- Board **cannot** change or send anything.
- Tickets Admin and Board **cannot** open the list of campaigns, only a campaign's own page.
- Members other than Admin, Users Admin, Tickets Admin and Board **cannot** see another member's campaign codes, on that member's profile or anywhere else.

## Concepts

- **Campaign**: one set of codes with the message that goes with them.
- **Code**: one value to hand out, imported from a file or generated through Tickets.
- **Grant**: which human holds which code.
- **Wave**: one sending to one team.

## Triggers

- **Sending a wave** gives each member it reaches the next free code in import order and emails it to them.
- **Sending a wave** also puts a notice in each member's inbox, in their own language, with a link to their profile.
- **Every change to a campaign** is audited under the name of whoever made it.
- **Sending a wave** writes one audit entry for each member who gets a code.
- **An audit entry about a campaign** never contains a code or the message text.
- **A data export** holds the member's codes with their dates.
- **Erasing a member** deletes their grants, but the codes stay used and are not handed out again.
- **Merging accounts** moves the campaign codes to the surviving account.
- **Merging two accounts with a code from the same campaign** keeps the surviving account's code and deletes the other grant, whose code is not handed out again.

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
