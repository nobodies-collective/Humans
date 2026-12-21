<!-- freshness:triggers
  src/Sections/Humans.MailerLite/Domain/**
  src/Sections/Humans.MailerLite/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables MailerLite owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# MailerLite data model

The rules are in [MailerLite.md](MailerLite.md).

## MailerLiteSyncState

**Table:** `mailerlite_sync_states`. One row per key, overwritten on every run: the current state, never a history.

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK, stable across runs; audit entries point at it |
| Key | string (64) | The audience key, or `import-reconciliation` for the import |
| LastSyncAt | Instant | When it last ran |
| Summary | string (1000) | The text the dashboard shows |
| GroupId, GroupName | string? (64, 200) | The MailerLite group pushed to; empty on the import row |
| Candidates, ExcludedUnsubscribed, Created, Assigned, AlreadyAssigned, Unassigned, Errors | int | Outcome of an audience push; zero on the import row |

There is no unique index on `Key`; see the traps in [MailerLite.md](MailerLite.md#architecture).
