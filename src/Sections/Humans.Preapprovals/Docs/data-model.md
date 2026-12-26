<!-- freshness:triggers
  src/Sections/Humans.Preapprovals/Domain/**
  src/Sections/Humans.Preapprovals/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Preapprovals owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Preapprovals data model

The rules are in [Preapprovals.md](Preapprovals.md).

Ids of people and expense reports are scalar: no foreign key, no navigation property.

## PreapprovalProgram

**Table:** `preapproval_programs`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Name | string(200) | |
| Description | string(2000)? | |
| Kind | ProgramKind (string) | |
| PerPersonAmount | decimal(18,2)? | Set on fixed programs only |
| TotalCeiling | decimal(18,2)? | Null means no ceiling |
| HoldedAccountNumber | int | The account expenses book to, chosen from Finance's accounts |
| HoldedAccountId | string(64) | Holded's id of that account |
| AcceptsApplications | bool | |
| ClaimBy | LocalDate | Claim deadline, end of day in the association's time zone |
| Status | ProgramStatus (string) | |
| CreatedByUserId | Guid | |
| CreatedAt / UpdatedAt | Instant | |

**Indexes:** `Status`.

## ProgramManager

**Table:** `preapproval_program_managers`

| Property | Type | Notes |
|----------|------|-------|
| ProgramId | Guid | PK part, FK, cascade delete |
| UserId | Guid | PK part, indexed |
| AddedByUserId | Guid | |
| AddedAt | Instant | |

## PreapprovalGrant

**Table:** `preapproval_grants`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| ProgramId | Guid | FK, delete restricted |
| BeneficiaryUserId | Guid | Who the promise is to |
| Label | string(200)? | The art project; null for travel |
| MaxAmount | decimal(18,2) | |
| Status | GrantStatus (string) | |
| ApplicationNote | string(2000)? | |
| RequestedAmount | decimal(18,2)? | What was asked for, in a per-grant program |
| DecidedByUserId / DecidedAt | Guid? / Instant? | Null while Applied |
| ExpenseReportId | Guid? | Set at claim, kept after |
| CreatedAt / UpdatedAt | Instant | |

**Indexes:** `(ProgramId, Status)`, `BeneficiaryUserId`, `ExpenseReportId`.

## ReminderSent

**Table:** `preapproval_sent_reminders`

| Property | Type | Notes |
|----------|------|-------|
| GrantId | Guid | PK part, FK, cascade delete |
| Kind | ReminderKind (string) | PK part |
| ClaimBy | LocalDate | PK part: the deadline the reminder announced |
| SentAt | Instant | |

## Enums

| Enum | Values |
|------|--------|
| GrantStatus | Applied, Open, Claimed, Consumed, Declined, Revoked |
| ProgramKind | FixedPerPerson, PerGrantAmount |
| ProgramStatus | Open, Closed |
| ReminderKind | D14, D3 |
