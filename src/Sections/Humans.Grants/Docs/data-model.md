<!-- freshness:triggers
  src/Sections/Humans.Grants/Domain/**
  src/Sections/Humans.Grants/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Grants owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Grants data model

The rules are in [Grants.md](Grants.md). User ids and the event id are bare references to other sections, with no foreign key.

## GrantProgram

**Table:** `grant_programs`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Name | string(200) | |
| Entitles | string(500) | What the person gets, shown to them word for word |
| Description | string(2000)? | Never shown to holders |
| Year | int | The event's year; used by itself only when the event cannot be found |
| EventSettingsId | Guid? | The event, from Settings. Null only on old programs. Indexed |
| IssuedBy | GrantIssuer | `Managers` or `Source` |
| SourceKey | string(32)? | The key of the section that fills it; set only for `Source` |
| GrantsExpireOn | LocalDate? | Default expiry for its grants; null means never |
| Status | GrantProgramStatus | `Open` or `Closed` |
| CreatedByUserId | Guid | |
| CreatedAt, UpdatedAt | Instant | |

## GrantProgramManager

**Table:** `grant_program_managers`

| Property | Type | Notes |
|----------|------|-------|
| ProgramId | Guid | PK with `UserId`. FK → GrantProgram, cascade |
| UserId | Guid | The manager. Indexed |
| AddedByUserId | Guid | |
| AddedAt | Instant | |

## Grant

**Table:** `grants`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| ProgramId | Guid | FK → GrantProgram, restrict |
| UserId | Guid | The holder. Indexed |
| SourceRef | string(128)? | The other section's own reference, such as an application id |
| ExpiresOn | LocalDate? | Overrides the program's date |
| IssuedAt, IssuedByUserId | Instant, Guid | |
| NotifiedAt | Instant? | The last time a notice was sent, whether or not it arrived |
| RevokedAt, RevokedByUserId | Instant?, Guid? | Null while the grant is live |
| RevokeReason | string(500)? | |

Unique on (`ProgramId`, `UserId`) where `RevokedAt` is null.
