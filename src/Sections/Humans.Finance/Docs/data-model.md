<!-- freshness:triggers
  src/Sections/Humans.Finance/Domain/**
  src/Sections/Humans.Finance/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Finance owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Finance data model

The rules are in [Finance.md](Finance.md).

Ids of members, categories and files are scalar: no table has a navigation property.

## HoldedCategoryMap

**Table:** `finance_holded_category_maps`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| BudgetCategoryId | Guid | Budget.BudgetCategory (scalar only) |
| HoldedAccountNumber | int | Reserved account number in Holded |
| HoldedAccountId | string | Holded's internal account id |
| Tag | string | Dash-free normalized fallback tag (Holded strips separators) |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

## HoldedManagedAccount

**Table:** `finance_holded_managed_accounts`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| HoldedAccountNumber | int | Unique. Reserved account number in Holded. |
| HoldedAccountId | string | Unique. Holded's internal account id. |
| Label | string | The name the account was created or linked with. |
| IsActive | bool | Retirement flag. |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

## HoldedCreditorContact

**Table:** `finance_holded_creditor_contacts`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | The linked member. Unique |
| HoldedContactId | string(64) | Holded's id for the contact when the link was made. Names it only until there is a number |
| SupplierAccountNum | int? | The member's account, e.g. 40000004: the link. Saved once and never changed. Null until Holded numbers a new contact. Indexed, not unique |
| Source | CreditorContactSource | `Auto` (linked by the first expense push) or `Manual` (linked by a finance admin). String-converted, max 16. |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

## SepaPayoutFile

**Table:** `finance_sepa_payout_files`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK. Also the source of the file's `MsgId`. |
| GeneratedAt | Instant | Indexed. |
| GeneratedByUserId | Guid | The finance admin who pressed Generate. |
| FileName | string(128) | The download name, so a copy still on the treasurer's disk can be identified. |
| Checksum | string(64) | SHA-256 of the UTF-8 XML, lowercase hex. |
| Xml | text | The generated file, verbatim. |

## SepaPayoutTransfer

**Table:** `finance_sepa_payout_transfers`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK. Tags every Holded posting the booking makes |
| FileId | Guid | The file it belongs to. Indexed; intra-section, no nav property. |
| UserId | Guid | The member paid. Indexed. |
| SupplierAccountNum | int | The creditor account the balance was read from. |
| HoldedContactId | string(64)? | The contact whose details this transfer paid. Null on old rows |
| CreditorName | string(70) | As written into `Cdtr/Nm` — already SEPA-normalized. |
| Iban | string(34) | **Unmasked.** Stored as written into the XML. |
| IbanMasked | string(34) | What logs, audit entries and cross-section rows use instead. |
| Amount | numeric(12,2) | EUR. |
| BookedAt | Instant? | Null = not booked |
| BookedByUserId | Guid? | Null on a booked row = booked by the sweep, before only a finance admin could |
| HoldedBankMovementId | string(64)? | The bank line it was booked against. Null on old rows |
| ReconciledAt | Instant? | When Holded confirmed the bank line against the postings |
| HoldedPaymentRefs | text? | Comma-joined Holded payment ids in posting order, with `unconfirmed:` marks and `entry:<amount>` for the journal entry. A retry resumes from them |
| WithdrawnAt | Instant? | When a finance admin withdrew it. Never set together with `BookedAt` |
| WithdrawnByUserId | Guid? | Who withdrew it |

## StripeLedgerLink

**Table:** `finance_stripe_ledger_links`

| Property | Type | Purpose |
|----------|------|---------|
| LedgerAccountNum | int | PK. The Holded 441xxxxx account. |
| StripeAccountId | string (64) | The Stripe `acct_…` id whose mirrored balance is that account's "At the source" figure on `/Finance`. |

## FinanceSettings

**Table:** `finance_settings`. One row (`Id` 1), created on the first save from the Finance tab of `/Settings`
(`FinancePolicies.Manage`, audited as `FinancePleoSettingsUpdated`). Unset values switch Pleo booking off; nothing is
inferred.

| Property | Type | Purpose |
|----------|------|---------|
| PleoHoldedContactId | string? (64) | The Holded contact every Pleo purchase is booked on ("Pleo card purchases"). |
| PleoHoldedTreasuryId | string? (64) | The Holded treasury (57200003) every Pleo purchase is paid from. |

## PleoBookingClaim, PleoReceiptUpload

**Tables:** `finance_pleo_booking_claims` (PK `PleoEntryId`, `ClaimedAt`) and `finance_pleo_receipt_uploads`
(PK `PleoEntryId` + `ReceiptId`, `UploadedAt`, `Confirmed`). Pleo ids only, no Holded id and no personal data. A
claim is written before a Pleo entry's purchase is created; an upload row when a receipt was sent to that purchase
(`Confirmed` is false when Holded did not answer).

## ManualTodoItem

**Table:** `finance_manual_todo_items`. The lines a finance admin adds by hand to `/Finance/ToDo`.

| Property | Type | Purpose |
|----------|------|---------|
| Id | Guid | PK. |
| Text | string (200) | Required. What is left to do, as typed. |
| Amount | decimal? (12,2) | Euros; null when none was given. |
| CreatedAt | Instant | When it was added. Open items list oldest first. |
| DoneAt | Instant? | When it was ticked off; null while open. Ticking an item twice is refused. |

No user id: who added or ticked an item is in the audit log (`FinanceManualTodoItemAdded`,
`FinanceManualTodoItemDone`), which is its history.

## DailyAccountDifference

**Table:** `finance_daily_account_differences`. One row per org-zone day for the chart on `/Finance/ToDo`.

| Property | Type | Purpose |
|----------|------|---------|
| Date | LocalDate | PK. Recording the same day again overwrites the row. |
| Difference | decimal (12,2) | Sum over the Cash on hand accounts whose source balance is known of the unsigned difference between the source and Holded. |
| RecordedAt | Instant | When the row was last written. |

## PaymentDetails

**Table:** `finance_payment_details`

| Property | Type | Purpose |
|----------|------|---------|
| UserId | Guid | PK. The member — bare id, no FK to `users`. |
| Iban | string? (34) | Normalized, **unmasked**. Null records a removal. |
| UpdatedAt | Instant | Last write. |
