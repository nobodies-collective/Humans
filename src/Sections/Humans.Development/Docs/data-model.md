<!-- freshness:triggers
  src/Sections/Humans.Development/Domain/**
  src/Sections/Humans.Development/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The table Development owns and what its fields mean: review when the entity or its EF configuration changes.
-->

# Development data model

The rules are in [Development.md](Development.md).

## DemoLedgerEntry

What the removed in-app demo recorded about each row it made. Nothing reads or writes it any more, and a migration will drop it. It holds ids of invented people only, so it is not personal data. The table does not exist in Production.

**Table:** `demo_ledger`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK, worked out from `Key` and `Generation` |
| Key | string (200) | What the row is in the story |
| Generation | int | Which build made it |
| EntityId | Guid | The row in its own section (scalar only) |
| State | `DemoLedgerState` (string 32) | |
| Note | string (500)? | Why a row was left behind |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

**Indexes:** `Generation`.

## Enums

Stored as strings.

| Enum | Values |
|------|--------|
| DemoLedgerState | Pending, Made, Retiring, Retired, LeftBehind |
