<!-- freshness:triggers
  src/Sections/Humans.MailerLite/**
  tests/Humans.MailerLite.Tests/**
  tests/Humans.Integration.Tests/Controllers/MailerLitePageRenderTests.cs
-->
<!-- freshness:flag-on-change
  Import classification/reset rules, "Humans - " group write guard, audience-to-group map, idempotency invariants, and admin routes. Review when MailerLite services, audiences, client, or architecture-test pins change.
-->

# MailerLite

## Purpose

MailerLite connects Humans to the newsletter service of the same name. It brings in what people signed up for on the website, and sends out the audiences Humans works out, so the newsletter reaches the right people.

**What good looks like.** Somebody who unsubscribes, in Humans or in a newsletter, gets no more newsletters. Somebody who signs up on the website is known to Humans once, under one account. The groups in MailerLite match the audiences in Humans, and an Admin can see any difference before changing anything.

**Deliberate choices.** When the two sides disagree about consent, the answer that sends less wins, unless the member chose for themselves later. Humans writes only to groups it made, so it can never disturb the ones people keep by hand. Nothing is sent on a schedule until somebody turns that on. When Humans cannot tell whose address it is, it skips it.

**Out of scope.** Writing and sending newsletters, which happens in MailerLite, and deciding who is in an audience ([MailingList](../../Humans.MailingList/Docs/MailingList.md)).

## Invariants

### Import

- **MailerLite-1.** The import reads only the MailerLite group named `Website`, and refuses to run if it is not there.
- **MailerLite-2.** The import gives each member one Marketing preference, even if they have several addresses.
- **MailerLite-17.** If any address of a member opted out in MailerLite, the import counts the member as opted out.
- **MailerLite-18.** If all addresses of a member have the same choice in MailerLite, the import uses the one with the latest action.
- **MailerLite-3.** An address that bounced or was reported as junk always turns Marketing off, even against the member's own choice.
- **MailerLite-4.** Except under MailerLite-3, a member's own choice on a preferences page, by unsubscribe link, at ticket checkout or by confirming a newsletter signup wins over an older one in MailerLite.
- **MailerLite-5.** A subscriber who never confirmed their sign-up is skipped.
- **MailerLite-6.** An address that could belong to more than one human is skipped and nothing about it changes.
- **MailerLite-7.** The import makes a new contact for an address that Humans does not know.
- **MailerLite-19.** The import moves an address that an account holds unconfirmed to a new contact.
- **MailerLite-20.** If the import cannot move an unconfirmed address to a new contact, the address stays where it was.
- **MailerLite-8.** The import never brings back an address that was erased from Humans.
- **MailerLite-9.** Running the import twice with nothing changed changes nothing the second time.
- **MailerLite-10.** A Marketing opt-in that the import made for somebody outside the `Website` group goes back to "no choice made", not to an opt-out, unless they first agreed before 19 May 2026.

### Audiences

- **MailerLite-11.** Humans changes only MailerLite groups whose name starts with `Humans - `.
- **MailerLite-12.** Somebody whom MailerLite lists as unsubscribed, bounced or junk is never put in an audience group.
- **MailerLite-21.** A push takes somebody out of an audience group if MailerLite lists them as unsubscribed, bounced or junk.
- **MailerLite-13.** A member who turns Marketing off or asks for deletion leaves every audience group at the next push.
- **MailerLite-14.** A member without an email address to write to is left out of the push.

### Erasure

- **MailerLite-15.** Erasing a member asks MailerLite to forget every confirmed address of that account for good, not just to unsubscribe it.
- **MailerLite-16.** Erasing an account that was merged away never touches the surviving account's addresses.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Admin | Everything: the dashboard, previewing and running the import, comparing and pushing audiences, refreshing the copy of MailerLite |

## Negative Access Rules

- Anyone who is not an Admin **cannot** open the MailerLite pages.
- Anyone who is not an Admin **cannot** start an import or a push.
- The import **cannot** start from a schedule.

## Concepts

- **Subscriber**: one address in MailerLite, with a status: active, unsubscribed, unconfirmed, bounced or junk.
- **Import plan**: what the import would do, shown before it is done and worked out again when it runs. It is never stored.
- **Clearing** (a reset in the code): removing a Marketing choice so the member counts as never asked.
- **Audience**: a group of humans defined in MailingList, copied to one MailerLite group.
- **Push**: making a MailerLite group match its audience.

## Triggers

- **Running the import** writes one audit entry with totals.
- **Every contact that the import creates and every Marketing choice it changes** gets its own audit entry, written by Users or Email.
- **Pushing an audience** writes one audit entry with totals and without any name or address.
- **A scheduled push** of all audiences runs only when `MailerLite:AudienceSyncCron` is set.
- **An audience that fails** in a scheduled push does not stop the other audiences.
- **A scheduled push** in which any audience failed shows as failed.
- **Asking for deletion** leaves the member a subscriber in MailerLite until their account is erased.
- **Cancelling a deletion** puts the member back in their audience groups at the next push.
- **Erasing a member** asks MailerLite to forget them, which it finishes within 30 days.
- **A data export** has no part for MailerLite, because the choices are in Email's part and the addresses in Users' part.

## Architecture

**Owning services:** `MailerLiteImportService`, `MailerLiteAudienceSyncService`, `MailerLiteClient` (the connection), `MailerLiteGdprContributor` (erasure)
**Owned tables:** `mailerlite_sync_states`
**Caching:** `MailerLiteClient` keeps the subscribers and groups in memory until an Admin refreshes.

This section has no public interface.

What the code does on purpose, and a change could easily break:

- **Demo data must never reach MailerLite.** Creating it is refused while an API key is set.
- **The copy in memory never expires.** Only Refresh replaces it. A refresh that fails part way throws the copy away, because decisions about consent on half a list would be wrong.
- **Subscribers are asked for with `include=groups`.** Without it MailerLite sends no groups and everybody looks like they are in none.
- **Forgetting uses `/forget`.** MailerLite's plain delete keeps the person's history. "Not found" counts as success.
- **`gmail.com` and `googlemail.com` are the same mailbox**, in matching, clearing and erasure.
- **Too many requests are tried again**, three times in all, waiting as long as MailerLite asks up to 90 seconds.
- **Subscribers are created one by one**, because MailerLite's bulk call answers before the work is done.
- **Renaming a group leaves the old one behind** in MailerLite, full of people.
- **The database does not stop two rows for one key.** A lock in the app does.
- **The key `import-reconciliation` belongs to the import.** No audience may use it.
- **MailerLite's API key opens everything**; it cannot be limited to some groups. The name check in `MailerLiteClient` is the only guard.
- **19 May 2026 is the day a wrong import read the whole account.** Opt-ins from before that day are real.

## Reference

- [Data model](data-model.md): the table and its fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [audience debug screen](features/audience-debug-screen.md)
