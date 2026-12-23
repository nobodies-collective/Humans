<!-- freshness:triggers
  src/Sections/Humans.Auth/Domain/**
  src/Sections/Humans.Auth/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Auth owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Auth data model

The rules are in [Auth.md](Auth.md).

## SystemRole

One period in which a person holds a system role.

**Table:** `auth_role_assignments`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | Who holds it; plain column, no foreign key |
| RoleName | string(256) | A name from the role catalog |
| ValidFrom | Instant | |
| ValidTo | Instant? | Null while the role has no end; always after `ValidFrom` |
| Notes | string(2000)? | The reason; a note given when ending the role is added to it |
| CreatedAt | Instant | |
| CreatedByUserId | Guid | |

**Indexes:** UserId; RoleName; (UserId, RoleName, ValidFrom); (UserId, RoleName) where ValidTo is null

## SystemRolePermission

A permission ticked onto a system role. Holds no personal data.

**Table:** `auth_role_permissions`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| RoleName | string(256) | |
| PermissionKey | string(256) | `<Noun>.<Verb>`; a key no section declares grants nothing |

There is no unique index: a save writes only the differences.
