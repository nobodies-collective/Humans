<!-- freshness:triggers
  src/Sections/Humans.Tickets/Domain/**
  src/Sections/Humans.Tickets/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Tickets owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Tickets data model

The rules are in [Tickets.md](Tickets.md).

Ids of members, events and grant programs are scalar: no table has a navigation property to another section. Amounts ending in `Minor` are cents. Some columns keep an older name; the notes give it.

## TicketingSettings

**Table:** `ticket_sales_events`, one row per event

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK. Other tables refer to it in a column named `SalesEventId` |
| EventSettingsId | Guid | Unique. The Settings event |
| PlatformKey | string | `boxoffice`, `pretix` or `hievents`. Column `BackendKey` |
| PlatformEventRef | string? | The event's id inside the platform. Column `BackendEventRef` |
| Mode | TicketSalesMode | `Closed`, `Open`, `ResaleOnly`, `InvitedOnly` |
| SalesCloseAt | Instant? | No order opens at or after it |
| Capacity | int | Paid tickets plus tickets held by unpaid orders |
| TicketVatRate | decimal | A fraction: 0.10 is 10% |
| Waves | jsonb `waves` | Name, last day (inclusive), price |
| VipTotalsMinor | long[] | Totals of the VIP buttons. Column `SupporterTotalsMinor` |
| PriceRules | jsonb `price_rules` | Grant program, kind (`ClassPrice`, `Discount` stored as `Credit`, `WavePin`, `EarlyAccess`), amount, label |
| ChildTypes | jsonb `child_types` | Name, under which age, price |
| DonationPurposes | string[]? | Empty or null is one general donation |
| Switches | jsonb? `switches` | Resale scheme, tickets for others, donations, mailing list opt-in, companion tickets. Null reads as the defaults |
| TermsFolder | string? | Folder of the ticket rules in the legal repository |
| ResaleOpenedAt | Instant? | Null while resale is paused |
| CancelledAt, CancelledByUserId, CancelReason | | Set when the event is cancelled |
| PersonalDataErasedAt | Instant? | When the platform erased the event's personal data |
| CreatedAt, UpdatedAt | Instant | |

## TicketCheckoutOrder

**Table:** `ticket_checkout_orders`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK. Its first 8 hex digits are the reference people see |
| TicketingSettingsId | Guid | Column `SalesEventId` |
| BuyerUserId | Guid | |
| BuyerName, BuyerEmail | string | Removed on erasure |
| PlatformKey, PlatformOrderId | string | Unique together. Columns `BackendKey`, `BackendOrderId` |
| PaymentUrl, AdminUrl | string? | The pay page, and the order in the platform's own admin |
| State | TicketCheckoutOrderState | `Created`, `Pending`, `Processing`, `Paid`, `Failed`, `Expired`, `Cancelled` |
| Currency, Culture | string | |
| TotalMinor | long | Never changes |
| FeeMinor | long? | What the payment cost; null while unknown |
| PaymentMethod | string? | |
| PaidAt | Instant? | |
| RefundedMinor | long | What went back, as the platform reports it |
| ChargedBackMinor | long | What the buyer's bank holds. Column `DisputedMinor` |
| TermsFolder, TermsVersion | string? | The ticket rules accepted; the version is a commit |
| CancellationEmailedAt | Instant? | When the buyer was told the event is cancelled |
| ExpiresAt | Instant | When an unpaid order lets its tickets go |
| Lines | jsonb `lines` | See below |
| CreatedAt, UpdatedAt | Instant | |

**Line:** kind (`Ticket`, `Donation`), description, amount, VAT rate; for a ticket also the holder's name, email and id (stored as `AttendeeName`, `AttendeeEmail`, `AttendeeUserId`), holder kind, the adult line a child rides on, wave, class program and label, discounts (stored as `CreditsMinor`) and the resale offer it buys; for a donation its purpose.

## TicketCheckoutTicket

**Table:** `ticket_checkout_tickets`. Unique (`OrderId`, `LineIndex`).

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| TicketingSettingsId | Guid | Column `SalesEventId` |
| OrderId, LineIndex | Guid, int | The paid line it was issued for |
| Kind | TicketHolderKind | `Adult`, `Child`, `Companion` |
| ParentTicketId | Guid? | The adult ticket a child or companion belongs to |
| HolderUserId | Guid? | Null for a child, or a companion without an account |
| HolderName, HolderEmail | string | Removed on erasure |
| Barcode | string | Unique. What the QR code holds |
| PricePaidMinor, DiscountsMinor | long | `DiscountsMinor` is column `CreditsMinor` |
| WaveName | string | The wave, or the child ticket type |
| ClassProgramId, ClassLabel | | Null when priced by wave |
| State | TicketCheckoutTicketState | `Valid`, `Offered`, `Resold`, `Void` |
| IssuedAt, VoidedAt, VoidReason | | |
| JoinInvitationDueAt | Instant? | When the invitation to volunteer is due; cleared once sent |

## TicketCheckoutRefund

**Table:** `ticket_checkout_refunds`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK, and the platform's idempotency key |
| OrderId | Guid | |
| AmountMinor | long | |
| Reason | string | |
| State | RefundState | `Pending`, `Succeeded`, `Failed`, `ManualRequired` |
| PlatformRefundId | string? | Column `BackendRefundId`. Null means the platform never answered |
| FailureReason, ManualRefundUrl | string? | |
| RequestedByUserId | Guid? | Null for the evening resale batch |
| CreatedAt | Instant | |

## TicketCheckoutOrderEvent

**Table:** `ticket_checkout_order_events`, append-only

| Property | Type | Notes |
|----------|------|-------|
| Id, OrderId | Guid | |
| At | Instant | |
| Kind | TicketCheckoutOrderEventKind | `PlatformRefused` is stored as `BackendRefused` |
| Detail | string | Amounts, states and platform ids; no names or emails |
| ActorUserId | Guid? | Null for automation |

## TicketResaleOffer

**Table:** `ticket_resale_offers`, one row each time a ticket is offered

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| TicketingSettingsId | Guid | Column `SalesEventId` |
| TicketId, HolderUserId | Guid | |
| OfferedAt | Instant | The place in the queue |
| State | TicketResaleOfferState | `Open`, `Reserved`, `Sold`, `Withdrawn` |
| RefundOwedMinor | long | What the holder paid |
| ReservedByOrderId, SoldToOrderId | Guid? | |
| SoldAt, WithdrawnAt | Instant? | |
| RefundId | Guid? | Set by the evening batch |
| Invites | jsonb `directed_invites` | Email, SHA-256 of the link's token, when sent. The token is never stored |
| DirectedInviteCount | int | Summed over a ticket's offers for the limit |
| DirectedUsedAt, UnsoldNotifiedAt | Instant? | |

## TicketCompanionRequest

**Table:** `ticket_companion_requests`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| TicketingSettingsId | Guid | Column `SalesEventId` |
| TicketId | Guid | The adult ticket |
| HolderUserId, CompanionUserId | Guid | |
| Note, DecisionNote | string | The holder's reason and the team's answer |
| State | TicketCompanionRequestState | `Pending`, `Approved`, `Declined`, `Withdrawn` |
| RequestedAt, DecidedAt, DecidedByUserId | | |
| CompanionTicketId | Guid? | The ticket issued on approval |

## EventParticipation

**Table:** `ticket_event_participations`. Unique (`UserId`, `EventSettingsId`).

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | |
| EventSettingsId | Guid? | Null only on old rows whose year has no event |
| Year | int | |
| Status | ParticipationStatus? | `NotAttending`, `Ticketed`, `Attended`, `NoShow`. Null reads as unknown |
| Source | ParticipationSource | `UserDeclared`, `TicketSync` (checkout and the gate), `AdminBackfill` |
| DeclaredAt | Instant? | |
| CheckedInAt | Instant? | First arrival |

## TicketForecast

**Table:** `ticket_forecasts`, one row per event, made with its first day

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK, and the secret in the shared link |
| EventSettingsId | Guid | Unique. The Settings event |
| OverrideLow, OverrideHigh | int? | The range set by hand; null when calculated |

## TicketForecastSnapshot

**Table:** `ticket_forecast_snapshots`. Unique (`EventSettingsId`, `Date`).

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| EventSettingsId | Guid | The Settings event |
| Date | LocalDate | In the event's time zone |
| Sold | int | Tickets held that day |
| Low, High | int | The range shown |
| ModelKey | string? | The model that calculated it; null when set by hand |

## TicketSettings

**Table:** `ticket_settings`, one row

| Property | Type | Notes |
|----------|------|-------|
| Id | int | Always 1 |
| PostEventHoldDays | int? | Null reads as 30 |
| IsScheduledSyncEnabled | bool | Unused |

## TicketOrder

**Table:** `ticket_orders`. Ticket Tailor purchases; read only, apart from matching and erasure.

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| VendorOrderId | string | Unique |
| VendorEventId, VendorDashboardUrl | string | |
| BuyerName, BuyerEmail | string | Removed on erasure |
| PiiErasedAt | Instant? | |
| MatchedUserId | Guid? | |
| TotalAmount, Currency | decimal, string | |
| DiscountCode, DiscountAmount | | |
| DonationAmount | decimal | Standalone donation lines |
| VatAmount | decimal | Computed by Humans, not the vendor |
| PaymentStatus | TicketPaymentStatus | |
| StripePaymentIntentId, PaymentMethod, PaymentMethodDetail | string? | |
| StripeFee, ApplicationFee | decimal? | |
| FeeTax, WithheldTax | decimal? | VAT on Stripe's fees, and tax Stripe withheld. Null on older orders |
| PurchasedAt, SyncedAt | Instant | |

## TicketAttendee

**Table:** `ticket_attendees`. Ticket Tailor tickets.

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| VendorTicketId | string | Unique |
| TicketOrderId | Guid | FK to `ticket_orders` |
| AttendeeName, AttendeeEmail | string | Removed on erasure |
| PiiErasedAt | Instant? | |
| Barcode | string? | |
| MatchedUserId | Guid? | |
| TicketTypeName, Price | | |
| Status | TicketAttendeeStatus | `Valid`, `CheckedIn`, `Void` |
| CheckedInAt | Instant? | |
| VendorEventId, SyncedAt | | |

## TicketTransferRequest

**Table:** `ticket_transfer_requests`. Old requests to move a Ticket Tailor ticket; nothing writes them. Kept because an approved one says who a voided ticket went to.

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| OriginalTicketAttendeeId | Guid | FK to `ticket_attendees` |
| SenderUserId, ReceiverUserId, DecidedByUserId | Guid | |
| ReceiverLegalName, ReceiverEmail | string | As they were at the time. Removed on erasure |
| SenderReason, AdminNotes | string | |
| Status | TicketTransferStatus | `Pending`, `Approved`, `Rejected`, `Cancelled` |
| VendorResult, VendorMessage, NewVendorTicketId, VendorHoldId, VendorStepsJson | | Unused |
| RequestedAt, DecidedAt | Instant | |

## TicketSyncState

**Table:** `ticket_sync_states`, one row

| Property | Type | Notes |
|----------|------|-------|
| Id | int | Always 1 |
| VendorEventId | string | The last imported Ticket Tailor event; contact import reads it |
| LastSyncAt | Instant? | Shown on the dashboard |
| SyncStatus, LastError, StatusChangedAt | | Unused |
