<!-- freshness:triggers
  src/Sections/Humans.Permissions/**
  src/Humans.Base/Permissions/**
-->
<!-- freshness:flag-on-change
  The rules in PermissionService (coordinator holds all, reaches down the tree, top-level only, inactive and system owners, admin roles, system-wide holdings and permissions, the verb ladder) and the DI rule on owner kinds and sources.
-->

# Permissions

## Purpose

Permissions answers one question for the whole app: may this person do this, on this owner or system-wide? It is the one place that decides whether a person may act on a team, a work group or a camp, or do something that belongs to no owner, such as seeing the early-entry list.

**What good looks like.** Every guarded action in the app asks this section, and the admin page shows exactly what those checks would answer.

**Deliberate choices.** It stores nothing. The section that checks an action names it. The sections that own teams, work groups and camps say how they nest and which are closed. The sections that hand out roles say who holds what. Permissions are few on purpose: one is added when something needs it, not before.

**Out of scope.** Storing who holds what, and editing roles. Roles edits the roles on a team; Auth keeps the system roles and what they may do.

## Invariants

- **Permissions-1.** Someone who is not signed in holds no permission.
- **Permissions-2.** Admin holds every permission everywhere.
- **Permissions-3.** Whoever holds an owner's coordinator role holds every permission that can apply to that owner.
- **Permissions-4.** A permission held on an owner also counts on everything below it, and never on what is above or beside it.
- **Permissions-5.** A permission marked for top-level owners counts only when it is held on a top-level owner, because Google resources belong to a department, not to a sub-team.
- **Permissions-6.** Permission to manage something includes permission to view it.
- **Permissions-10.** Permission to view something gives read access only.
- **Permissions-7.** A role or permission held on a system team, or on a closed team, work group or camp, counts for nothing.
- **Permissions-11.** Only Admin and other system roles give rights on a system team, or on a closed team, work group or camp.
- **Permissions-8.** A permission without an owner comes only from a system role, never from a role on a team, work group or camp.
- **Permissions-9.** Apart from Admin, a system role gives only the permissions listed for it in code or ticked onto it by an Admin.

## Actors & Roles

| Actor | May |
|-------|-----|
| Admin, Board, Roles Admin | See every permission and who holds it, at `/Permissions/Admin` |

Nobody changes anything here. Team roles are changed in [Roles](../../Humans.Roles/Docs/Roles.md), system roles in [Auth](../../Humans.Auth/Docs/Auth.md).

## Negative Access Rules

- A coordinator **cannot** open the overview.
- `EarlyEntry.Manage` on one team **cannot** open the early-entry list of the whole event.

## Concepts

- **Owner**: what a permission is held on: a team, a work group or a camp.
- **Permission**: something a person may do, named `<Noun>.<Verb>`, such as `Shifts.Manage`. The verb is `View`, `Manage` or `Admin`.
- **System-wide permission**: one that belongs to no owner, such as `EarlyEntry.View`.
- **Holding**: one person holding a permission or the coordinator role, on an owner or system-wide.
- **Source**: a section that reports holdings. Roles reports team roles, Workgroups its members and coordinators, Camps its leads, Auth the system roles.
- **Owner kind**: a section's list of owners, with parent, active and system: Teams, Workgroups, Camps.

## Triggers

None. Permissions changes nothing. Roles and Auth audit a change to who holds what.

## Architecture

**Owning services:** `PermissionService` (the checks), `PermissionOverviewService` (the admin page)
**Owned tables:** none
**Caching:** one index of who holds what where, rebuilt when a source or an owner kind changes. Admin and the roles listed in code are read from Auth on each check.

The interfaces are in `src/Humans.Base/Permissions/`, so a section can use them without a reference to this project.

| Public interface | For |
|---|---|
| `IPermissionService` | Any section, to check the caller |
| `PermissionRequirement` | The same check as an authorization policy |
| `ISectionPermissions` | A section that declares permissions |
| `IOwnerKind`, `IPermissionSource` | A section with owners; a section that reports holdings |
| `IPermissionLookup` | What another person holds. Only the few callers analyzer HUM0054 allows |
| `PermissionsPolicies` | The policy of the overview page |

What the code does on purpose, and a change could easily break:

- **An owner kind's key never changes.** Other sections store it with their rows. It is 1 to 50 letters or digits.
- **A permission key is declared once, by one section.** Checking a key nobody declared throws; a stored key nobody declares grants nothing.
- **Splitting a noun needs Peter's yes.** Ordinarily a section has one.
- **A background job holds every permission.** `IPermissionService` treats a system caller as allowed; a section that needs a person checks for one itself.
- **Owner kinds and sources never ask for `IPermissionService` or `IAuthorizationService`.** They would be asking themselves.
- **Auth is a source but can't reference this project**, because this project references Auth. That is why the interfaces are in Base.
- **A merged account's old id holds nothing** in a policy check on an owner.

## Reference

- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which other sections it reads
