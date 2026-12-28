<!-- freshness:triggers
  src/Sections/Humans.Pleo/Domain/**
  src/Sections/Humans.Pleo/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Pleo owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Pleo data model

The rules are in [Pleo.md](Pleo.md).

## PleoEntry

**Table:** `pleo_entries`

| Property | Type | Notes |
|----------|------|-------|
| Id | string(64) | PK, Pleo's id |
| EmployeeId / TeamId | string(64)? | |
| CategoryId | string(64)? | Pleo's `accountId` |
| Family / SubFamily | string(64)? | The kind of entry |
| Status / ExportStatus / ReviewStatus | string(32)? | |
| PerformedAt / SettledAt / BookkeepingDate / CreatedAt / UpdatedAt | Instant? | |
| Currency / Minors | string(3) / long | As paid, without a sign, in the currency's smallest unit |
| AmountEur | decimal(14,2)? | Positive into the wallet, negative out; null without a euro figure |
| MerchantName | string(256)? | |
| MerchantCategoryCode / MerchantCountry | string(8)? | |
| Note | string(2000)? | |
| ReceiptCount | int | |
| Raw | jsonb | The entry as Pleo returned it |
| SyncedAt | Instant | |

## PleoEmployee

**Table:** `pleo_employees`

| Property | Type | Notes |
|----------|------|-------|
| Id | string(64) | PK, Pleo's id |
| FirstName / LastName | string(128) | |
| Code | string(32)? | |
| IsDeleted | bool | Left Pleo |
| SyncedAt | Instant | |

## PleoAccount

**Table:** `pleo_accounts` (Pleo's chart of accounts, which is Holded's)

| Property | Type | Notes |
|----------|------|-------|
| Id | string(64) | PK, Pleo's id |
| Code | string(16) | The Holded account number |
| Name | string(256) | |
| ExternalId | string(64)? | Holded's id |
| Archived | bool | |
| SyncedAt | Instant | |

## PleoBalance

**Table:** `pleo_balances` (one row)

| Property | Type | Notes |
|----------|------|-------|
| Id | int | Always 1 |
| Currency | string(3) | |
| CurrentMinors / AvailableMinors / PendingDebitsMinors | long | |
| SyncedAt | Instant | |

## PleoSyncState

**Table:** `pleo_sync_states` (one row, created by the first run)

| Property | Type | Notes |
|----------|------|-------|
| Id | int | Always 1 |
| SyncStatus | PleoSyncStatus (string) | Idle, Running, Error |
| LastSyncAt / StatusChangedAt | Instant? | |
| LastCount | int | Entries copied |
| SkippedCount | int | Entries without an id or kind, not copied |
| LastError | string(2000)? | |

## PleoCategory

**Table:** `pleo_categories`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Name | string(128) | The service refuses a duplicate |
| HoldedCode | string(16) | The Holded account number |
| PleoCategoryId | string(64)? | Unique |
| SetByUserId | Guid? | Who set it; null means the nightly copy |
| SetAt | Instant? | |
