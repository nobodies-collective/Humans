<!-- freshness:triggers
  src/Sections/Humans.Holded/Domain/**
  src/Sections/Humans.Holded/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Holded owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Holded data model

The rules are in [Holded.md](Holded.md).

Every table but `holded_api_calls` can be rebuilt from Holded, so dropping and resyncing is safe. Amounts keep Holded's raw sign.

## HoldedLedgerLine

**Table:** `holded_ledger_lines`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| EntryNumber | int | 0 until Holded numbers the entry |
| Line | int | |
| AccountNum | int | Indexed |
| Date | Instant | |
| Type | string(32)? | |
| Description | string? | |
| Debit / Credit | decimal(12,2) | |
| EntryId | string(64)? | Holded's id of the entry, shared by its lines. Unique with Line; null until read again |
| Checked | bool? | Manual tick; null until read again |
| LastSyncedAt / CreatedAt | Instant | |

## HoldedAccount

**Table:** `holded_accounts`

| Property | Type | Notes |
|----------|------|-------|
| Number | int | PK, the chart number |
| HoldedId | string(64) | What documents book to |
| Name | string(256) | |
| Group | string(128)? | |
| Debit / Credit / Balance | decimal(14,2) | Holded's own totals |
| Archived | bool | |
| SyncedAt | Instant | |

## HoldedPurchaseDoc

**Table:** `holded_purchase_docs`

| Property | Type | Notes |
|----------|------|-------|
| Id | string(64) | PK, Holded's id |
| DocNumber | string | |
| ContactName / ContactId | string / string(64)? | |
| Description | string? | |
| Date | LocalDate | In Madrid |
| Subtotal / Tax / Total | decimal(14,2) | |
| Currency | string(3) | |
| IsApproved | bool | |
| PaymentsPending | decimal(14,2)? | Still unpaid; null means unknown |
| Notes | string? | Null until read |
| Tags | string[] | Of the document and its lines |
| BookedAccountId | string(64)? | Of the first line |
| LastSyncedAt | Instant | |

## HoldedBankMovement

**Table:** `holded_bank_movements`

| Property | Type | Notes |
|----------|------|-------|
| TreasuryAccountId | string(64) | PK part |
| Id | string(64) | PK part |
| Date | LocalDate | Booking date, else value date |
| BookedAt | Instant? | To the second; for a Stripe feed, when the payment was made |
| Amount | decimal(14,2) | Negative is money out |
| ReconciledAmount | decimal(14,2)? | The part Holded has reconciled, signed like Amount; null until synced |
| Balance | decimal(14,2)? | The bank's balance after the line; null until synced |
| Description | string? | |
| Status | string(32) | pending, partial, reconciled |
| LastSyncedAt | Instant | |

**Indexes:** `(TreasuryAccountId, Date)`.

## HoldedContact

**Table:** `holded_contacts`

| Property | Type | Notes |
|----------|------|-------|
| Id | string(64) | PK, Holded's id |
| Name / TradeName | string? | |
| SupplierAccountNum | int? | The creditor account |
| Email / Phone / Mobile / Address | string? | |
| Iban / TaxCode | string(64)? | |
| LastSyncedAt | Instant | |

## HoldedSyncState

**Table:** `holded_sync_states`

| Property | Type | Notes |
|----------|------|-------|
| Kind | HoldedSyncKind (string) | PK part |
| Scope | string(64) | PK part: the treasury account for BankMovements, else empty |
| LastSyncAt | Instant? | Last success |
| SyncStatus | HoldedSyncStatus (string) | Idle, Running, Error |
| LastError | string(2000)? | A failure, or the accounts that still disagree |
| StatusChangedAt | Instant? | |
| LastCount | int | For Usage: calls this month |

**HoldedSyncKind:** Ledger, Accounts, FullSync, PurchaseDocs, Contacts, BankMovements, Usage.

## HoldedApiCall

**Table:** `holded_api_calls`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| CalledAt | Instant | Indexed |
| Endpoint | string(64) | Our name for the call |
| Method | string(8) | |
| StatusCode | int | |
| RateLimitRemaining / RateLimitWindow | int? / string(16)? | From the response headers |
