<!-- freshness:triggers
  src/Sections/Humans.Store/Domain/**
  src/Sections/Humans.Store/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Store owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Store data model

The rules are in [Store.md](Store.md).

Ids of camp seasons, teams, events and members are scalar: no foreign key, no navigation property.

## Product

**Table:** `store_products`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Year | int | The event's year, kept for the accounting reads |
| EventSettingsId | Guid? | The event whose catalog this is. Null only on old rows of a year that had no event |
| Name | string(200) | |
| Description | string(2000) | Markdown |
| UnitPriceEur | numeric(12,2) | Without VAT |
| VatRatePercent | numeric(5,2) | |
| DepositAmountEur | numeric(12,2)? | Per unit |
| HoldedRevenueAccountNum | int? | "Income account": where sales book to. Products may share one |
| HoldedExpenseAccountNum | int? | "Cost account" (`6290xxxx`). Stored and exported; nothing books to it |
| HoldedTransferAccountNum | int? | "Dept transfers" (`6299xxxx`): credited by team transfers |
| OrderableUntil | LocalDate | Order deadline |
| IsActive | bool | |
| CreatedAt / UpdatedAt | Instant | |

**Indexes:** `(Year, IsActive)`, `(EventSettingsId, IsActive)`.

## Order

**Table:** `store_orders`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| CampSeasonId | Guid? | Set on camp orders |
| TeamId | Guid? | Set on department orders |
| Year | int | The event's year, for the accounting reads. `0` on legacy rows until repaired |
| EventSettingsId | Guid? | Null only on legacy rows |
| Label | string(100)? | Column without a property; nothing uses it |
| State | OrderState (int) | The column every reader uses |
| StateName | OrderState? (string) | String copy of `State`, written with it; null on rows not changed since it was added |
| CounterpartyName / CounterpartyVatId / CounterpartyAddress / CounterpartyCountryCode / CounterpartyEmail | string? (200/50/500/2/320) | Billing details; empty on department orders |
| IssuedInvoiceId | Guid? | |
| CheckoutAttemptId / CheckoutSessionId / CheckoutAmountEur | Guid? / string(255)? / numeric(12,2)? | The one open Stripe checkout; set and cleared together |
| CreatedAt / UpdatedAt | Instant | |

**Indexes:** `State`, `CampSeasonId`, `TeamId`, `EventSettingsId`.

## OrderLine

**Table:** `store_order_lines`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| OrderId | Guid | FK, cascade delete |
| ProductId | Guid | FK, delete restricted |
| Qty | int | |
| UnitPriceSnapshot | numeric(12,2) | Price when added, then frozen at issuing |
| VatRateSnapshot | numeric(5,2) | As above |
| DepositAmountSnapshot | numeric(12,2)? | As above |
| AddedAt | Instant | |
| AddedByUserId | Guid | |

**Indexes:** `OrderId`.

## Payment

**Table:** `store_payments`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| OrderId | Guid | FK, cascade delete |
| AmountEur | numeric(12,2) | Negative is a refund |
| MethodName | PaymentMethod? (string) | Set on every insert |
| Status | PaymentStatus (string) | |
| ProductId | Guid? | On a deposit return: whose deposit. Null on old returns, which cover every deposit on the order |
| StripePaymentIntentId | string(200)? | Unique when present |
| ExternalRef | string(200)? | A Holded bank movement id or a Stripe refund id |
| ReceivedAt | Instant | Value date, or the moment of entry |
| RecordedByUserId | Guid? | |
| Notes | string(1000)? | A write-off's reason |

**Indexes:** `OrderId`; `StripePaymentIntentId` unique when not null.

## Invoice

**Table:** `store_invoices`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| OrderId | Guid | FK, unique, delete restricted |
| HoldedDocId | string(100) | Unique |
| HoldedDocNumber | string(50) | |
| IssuedAt | Instant | |
| IssuedByUserId | Guid | |
| RequestPayload / ResponsePayload | jsonb | What was sent to Holded and what came back |
| BookingState | InvoiceBookingState? (string) | Null reads as NotBooked |
| BookingNote | string(2000)? | Why booking waits or stopped |
| SentAt | Instant? | When Holded last emailed the invoice |

## StoreSettings

**Table:** `store_settings` (one row, created on first save)

| Property | Type | Notes |
|----------|------|-------|
| Id | int | Always 1 |
| StripeGatewayTreasuryId | string(64)? | |
| SimplifiedInvoiceThresholdEur | numeric(12,2) | Default 400 |
| DepositLiabilityAccountNum | int? | Unused |

## OrderState

| Value | Int | Description |
|-------|-----|-------------|
| Open | 0 | Running tab |
| InvoiceIssued | 1 | Prices frozen; payments continue |

## PaymentMethod

| Value | Description |
|-------|-------------|
| Stripe | Recorded from Stripe |
| BankTransfer | Received in the bank. Positive |
| Manual | Reserved; nothing writes it |
| DepositReturn | A returned deposit credited to the order. Positive |
| Refund | Money sent back in Stripe. Negative |
| WriteOff | A shortfall given up on. Positive; no money moved |

## PaymentStatus

| Value | Description |
|-------|-------------|
| Paid | Settled. The zero value, so inserts default to it |
| Pending | Not settled yet |
| Failed | Rejected or bounced |

## InvoiceBookingState

| Value | Description |
|-------|-------------|
| NotBooked | Booking has not run |
| WaitingForFeed | A payment is not in the feed yet; nothing was posted |
| Booked | Paid, reconciled, and the camp owes nothing |
| Stopped | Stopped before posting; can be retried |
| NeedsReview | Stopped after posting; finished by hand in Holded |
