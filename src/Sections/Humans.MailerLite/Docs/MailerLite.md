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

- **MailerLite-3.** An address that bounced or was reported as junk always turns Marketing off, even against the member's own choice.
- **MailerLite-4.** When Humans and MailerLite disagree about Marketing, the answer that sends less wins, unless the member chose for themselves later.
- **MailerLite-12.** Somebody whom MailerLite lists as unsubscribed, bounced or junk is in no audience group.
- **MailerLite-15.** Erasing a member also has MailerLite forget their addresses for good.
- **MailerLite-6.** An address that could belong to more than one person is skipped.
- **MailerLite-11.** Humans changes only the MailerLite groups it made itself.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Admin | Everything: the dashboard, previewing and running the import, comparing and pushing audiences, refreshing the copy of MailerLite |

## Concepts

- **Subscriber**: one address in MailerLite, with a status: active, unsubscribed, unconfirmed, bounced or junk.
- **Import plan**: what the import would do, shown before it is done and worked out again when it runs. It is never stored.
- **Clearing** (a reset in the code): removing a Marketing choice so the member counts as never asked.
- **Audience**: a group of humans defined in MailingList, copied to one MailerLite group.
- **Push**: making a MailerLite group match its audience.

## Triggers

None.

## Architecture

**Owning services:** `MailerLiteImportService`, `MailerLiteAudienceSyncService`, `MailerLiteClient` (the connection), `MailerLiteGdprContributor` (erasure)
**Owned tables:** `mailerlite_sync_states`
**Caching:** `MailerLiteClient` keeps the subscribers and groups in memory until an Admin refreshes.

This section has no public interface.

What the code does on purpose, and a change could easily break:

- **Test people must never reach MailerLite.** The key belongs in Production only.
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
