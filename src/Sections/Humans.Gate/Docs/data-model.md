<!-- freshness:triggers
  src/Sections/Humans.Gate/Domain/**
  src/Sections/Humans.Gate/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Gate owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Gate data model

The rules are in [Gate.md](Gate.md).

Ids of members and tickets are scalar: neither table has a navigation property.

## GateScanEvent

**Table:** `gate_scan_events`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| OccurredAt | Instant | Server clock; indexed |
| EventSettingsId | Guid? | The event evaluated at scan time. Legacy scans have no event ID. |
| ScannedByUserId | Guid | Signed-in account, the shared one at the kiosk; indexed |
| Barcode | string | Max 128 |
| TicketAttendeeId | Guid? | Ticket Tailor ticket, on old scans only |
| CheckoutTicketId | Guid? | Ticket sold by Humans; one of the two is set when the code is known |
| GuestUserId | Guid? | Member behind the ticket; cleared on erasure |
| Verdict | GateVerdict | string(40) |
| LaneId | string? | Max 64 |
| ClientScanAt | Instant? | Tablet's clock, for information only |
| OverrideByUserId | Guid? | Account the PIN was entered on; cleared on erasure |
| AdmitDedupeKey | string? | Max 128; the barcode on a standing admit, null otherwise; unique |
| UndoneAt | Instant? | |
| UndoneByUserId | Guid? | |
| UndoReason | string? | Max 1000 |

## GateSettings

**Historical table:** `gate_settings`. Current opening times live on the Settings event.

| Property | Type | Notes |
|----------|------|-------|
| Id | int | Always 1; the row is created on the first save |
| GeneralEntryOpensAt | Instant | `Instant.MinValue` means not set |

## GateVerdict

| Value | Meaning |
|-------|---------|
| Admitted | Came in during general entry |
| AdmittedEarly | Came in on early entry |
| AdmittedChildWithAdult | Child without ID, passed with the PIN |
| AdmittedEarlyOverride | Too early or early entry unknown, passed with the PIN |
| RejectedInvalid | Unknown, void or not usable |
| RejectedDuplicate | Already came in |
| RejectedTooEarly | |
| RejectedNameMismatch | ID did not match the ticket name |
| Unresolved | Amber, left without a decision |
