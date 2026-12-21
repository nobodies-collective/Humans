<!-- freshness:triggers
  src/Sections/Humans.Stripe/Domain/**
  src/Sections/Humans.Stripe/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Stripe owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Stripe data model

The rules are in [Stripe.md](Stripe.md).

Every table is a copy of Stripe, rebuilt per account. Amounts are in cents, with Stripe's sign. `AccountId` is Stripe's `acct_` id.

## StripeBalanceTransaction

**Table:** `stripe_balance_transactions`

| Property | Type | Notes |
|----------|------|-------|
| Id | string(64) | PK, Stripe's id |
| AccountId | string(64) | Indexed |
| Type / ReportingCategory | string(64) | |
| Status | string(32) | |
| Currency | string(3) | |
| Amount / Fee / Net | long | |
| Created | Instant | |
| AvailableOn | Instant | When the amount reaches the available balance |
| Description | string(1000)? | |
| SourceId | string(64)? | The charge, refund, dispute or payout behind it |
| PayoutId | string(64)? | Automatic payouts only |
| PaymentIntentId | string(64)? | |
| CustomerName / CustomerEmail | string(256)? | From the charge; a refund or dispute takes them from another row of the same payment |
| Metadata | jsonb? | The charge's metadata, such as order ids |
| Raw | jsonb | As Stripe returned it, without the charge's detail |
| SyncedAt | Instant | |

## StripePayout

**Table:** `stripe_payouts`

| Property | Type | Notes |
|----------|------|-------|
| Id | string(64) | PK, Stripe's id |
| AccountId | string(64) | Indexed |
| Amount | long | |
| Currency | string(3) | |
| Status | string(32) | |
| Automatic | bool | |
| Method | string(32)? | |
| Created / ArrivalDate | Instant | |
| BalanceTransactionId | string(64)? | |
| FailureCode / FailureMessage | string(64)? / string(1000)? | |
| StatementDescriptor | string(64)? | |
| SyncedAt | Instant | |

## StripeBalance

**Table:** `stripe_balances`

| Property | Type | Notes |
|----------|------|-------|
| AccountId | string(64) | PK part |
| Currency | string(3) | PK part |
| Available / Pending | long | |
| SyncedAt | Instant | |

## StripeSyncState

**Table:** `stripe_sync_states`

| Property | Type | Notes |
|----------|------|-------|
| AccountId | string(64) | PK |
| SyncStatus | StripeSyncStatus (string) | Idle, Running, Error |
| LastSyncAt / StatusChangedAt | Instant? | |
| LastCount | int | Rows copied |
| LastError | string(2000)? | |
