<!-- freshness:triggers
  src/Sections/Humans.Audit/Domain/**
  src/Sections/Humans.Audit/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Audit owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Audit data model

The rules are in [Audit.md](Audit.md).

## AuditLogEntry and TemporaryAuditLogEntry

**Tables:** `audit_log_entries` (permanent) and `audit_log_temporary_entries`. Both have the same columns. Database triggers `prevent_audit_log_update` and `prevent_audit_log_delete` refuse every change to the permanent table.

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Action | string (100) | Name of an `AuditActionDefinition` |
| SubjectType | string (100) | Such as `User` or `Team` |
| SubjectId | Guid | Row of another section (scalar only) |
| Description | text | No length limit. Older job entries start with the job's name |
| OccurredAt | Instant | |
| ActorUserId | Guid? | Users.User (scalar only); null for automation |
| JobName | string (100)? | Name of the automation; null for a person |
| TargetId | Guid? | Row of another section (scalar only) |
| TargetType | string (100)? | |

**Indexes:** `(SubjectType, SubjectId)`; `(TargetType, TargetId)`; `OccurredAt`; `Action`. The temporary table also has `ActorUserId`.
