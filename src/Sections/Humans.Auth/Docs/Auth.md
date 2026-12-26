<!-- freshness:triggers
  src/Sections/Humans.Auth/**
  src/Sections/Humans.Auth/Contracts/**
  src/Humans.Base/Constants/RoleNames.cs
  src/Humans.Base/Interfaces/ISectionRoles.cs
  src/Sections/Humans.Auth/Contracts/RoleCatalog.cs
  src/Sections/Humans.Auth/Section.cs
  src/Sections/Humans.Auth/Authorization/SystemRoleRules.cs
  src/Sections/Humans.Auth/Section.cs
  src/Humans.Web/Controllers/AccountController.cs
  src/Humans.Web/Authorization/**
  src/Humans.Web/Program.cs
  src/Humans.Web/Services/SignInMethodCounter.cs
  src/Humans.Web/Services/GateSignInThrottle.cs
  src/Humans.Base/Extensions/MemoryCacheExtensions.cs
  src/Humans.Base/Authorization/PolicyNames.cs
  src/Humans.Base/Authorization/RoleChecks.cs
  src/Sections/**/Authorization/**/*.cs
  src/Humans.Base/Interfaces/ISectionAccessMatrix.cs
  src/Humans.Base/Models/AccessMatrixData.cs
  src/Sections/**/Section.cs
  src/Humans.Base/ViewComponents/AccessMatrixViewComponent.cs
  src/Sections/Humans.Auth/AuthResource*.resx
-->
<!-- freshness:flag-on-change
  System-role temporal invariants, sign-in-link rate-limit/replay rules, role-name constants, and the access-matrix mechanism (AccessMatrixViewComponent over the static rows sections contribute through ISectionAccessMatrix, no DB table) — review when Auth services, role constants, claims transformation, or the access-matrix component/source change. The Auth resx is here for one reason: Auth_Email_SignInLinkSignup_Body promises the recipient the link works only once, and this doc asserts the code keeps that promise — reword the copy and this doc goes stale.
-->

# Auth

## Purpose

Auth decides how a person gets in and which system roles they hold. A member signs in with Google or with a link sent to their email. A few members also hold a system role, such as Admin, Board or Teams Admin, which gives them more rights in the app than other members.

**What good looks like.** Anyone with a verified address gets in without a password to remember, and never ends up with a second account. A role that is given or taken away counts from the next click. The Board can always see who holds which role, and since when.

**Deliberate choices.** Nobody needs a Google account. Roles are not deleted when they end, because the Board has to be able to see who could do what. What a role may do is ticked in the app by an Admin, except for Admin and Board, whose rights are fixed.

**Out of scope.** Accounts, profiles and email addresses are Users'. Roles on a team are Roles'. Working out what someone may do from the roles they hold is Permissions'. Applications and Board elections are Governance's.

## Invariants

**Signing in**

- **Auth-1.** A sign-in link works once, and only for fifteen minutes.
- **Auth-2.** Opening a sign-in link signs nobody in until the person confirms, so a mail scanner that follows links cannot use the link up.
- **Auth-3.** Asking for a sign-in link never reveals whether an address has an account.
- **Auth-4.** Only a verified address leads to an account, so an unverified address never signs anyone in to someone else's account.
- **Auth-5.** A provider such as Google signs someone in to an existing account by address only when the provider says it has verified that address.
- **Auth-6.** Once a person has proved who they are, no clean-up, merge or conflict stops them from signing in.
- **Auth-8.** Someone who is suspended, rejected or waiting for deletion is locked out, and reaches only their own pages (Auth-20).
- **Auth-20.** The pages a locked-out person still reaches are account status, profile, food answers, documents, alerts, mail settings, issues, tickets, data export and deletion.
- **Auth-23.** A locked-out person can look at their tickets, but not buy or sell any.
- **Auth-21.** Someone without their names filled in reaches only three things: the name form, their data export and the deletion of their account.

**System roles**

- **Auth-9.** Only an Admin can give or remove the Admin role.
- **Auth-22.** On the roles page, a Users Admin can give or remove every role except Admin and Board.
- **Auth-10.** Board seats are given and ended on Governance's Board page and nowhere else.
- **Auth-11.** A person holds a role at most once at a time.
- **Auth-12.** Ended roles stay on record.
- **Auth-19.** Roles only apply to current users, never to merged or deleted accounts.
- **Auth-13.** A change to someone's roles or to a role's permissions counts from their next request.
- **Auth-14.** Only an Admin ticks permissions onto a role, and no permission can give that right.
- **Auth-15.** Admin and Board carry no ticked permissions; their rights are fixed.
- **Auth-16.** Humans records who manually gave or removed a role and who changed its permissions.

**Personal data**

- **Auth-17.** The personal-data export contains the roles a person holds or held, with their dates.
- **Auth-18.** Erasing a person keeps the record of their roles, because the association must be able to show who held office (Ley Orgánica 1/2002, Arts. 11 and 14; GDPR Art. 17(3)(b)).
- **Auth-24.** Erasing a person ends their roles.

## Actors & Roles

| Actor | May |
|-------|-----|
| Anyone | Sign in or sign up with a link or a provider |
| Board | See who holds which system role |
| Users Admin | The same; give and take away every system role except Admin and Board seats |
| Admin | Everything above, for every role; tick permissions onto roles |

Who may give or end a Board seat: Admin and Users Admin, on `/Governance/Board`.

## Negative Access Rules

- The Board **cannot** give or take away a system role.
- A Users Admin **cannot** give or take away the Admin role.
- A Users Admin **cannot** change what a role may do.
- Nobody **can** give a role to an account that is missing, merged away or deleted.
- Nobody **can** sign up with an address on the erased list (Users-13).
- Nobody **can** link a provider login whose address is verified on another account.

## Concepts

- **System role**: a role that holds across the whole app, from a start date to an optional end date.
- **Role permission**: a permission ticked onto a system role. Everyone with the role holds it everywhere.
- **Role catalog**: the list of system roles. Each section declares its own; only Admin and Board are shared.
- **Sign-in link**: the one-time link sent by email. A login link opens an account, a signup link starts one.
- **Sign-in provider**: an outside service such as Google. The login page shows a button for each one that is configured.
- **Gate terminal**: the shared laptop at the gate, signed in with a password of its own ([Scanner](../../Humans.Scanner/Docs/features/gate-terminal-login.md)).

More words: [CONTEXT.md](CONTEXT.md).

## Triggers

- **Asking for another sign-in link within a minute** sends no second link.
- **Asking for a sign-in link** shows the same message whether or not a link is sent.
- When a link has expired, was used or is damaged, the page says which.
- When signup fails after confirming, the link can be used again.
- When someone stays away for fourteen days, they have to sign in again.
- **Giving or taking away a role** sends the person an inbox notice.
- **Deleting an account** ends all the person's roles without a notice.
- **Merging two accounts** moves the roles of the merged-away account to the surviving account.
- **Merging two accounts that hold the same role** drops the merged-away account's active one, and the surviving account keeps its own.
- **Too many wrong passwords at the gate terminal** make only that network address wait.
- **Too many wrong passwords at the gate terminal** never lock the account itself, so nobody can shut the gate out.

## Architecture

**Owning services:** `SystemRoleService` behind `CachingSystemRoleService` (roles and role permissions), `SignInLinkService` (sign-in links). The sign-in pages (`AccountController`), the provider setup and the access check on every request (`MembershipRequiredFilter`) are the Shell's.
**Owned tables:** `auth_role_assignments`, `auth_role_permissions`
**Caching:** all active roles and all role permissions in memory, cleared on every write and reloaded when a role starts or ends on its date.

| Public interface | For |
|---|---|
| `ISystemRoleService` | Reading roles and checking the caller's; most sections |
| `ISystemRoleWrite` | Governance (Board seats), Users (account deletion), Development |
| `ISignInLinkService` | The Shell's sign-in pages and Tickets' purchase page |
| `RoleCatalog` | The Shell, Guide and Development |

What the code does on purpose, and a change could easily break:

- **Renaming a system role needs a handover in the same change.** A role stored under a name the catalog does not list grants nothing. The handover rewrites the name in both tables and is marked `Retired`, so start-up runs it before anyone can sign in.
- **An old role name is never used again.** Start-up still renames or ends rows stored under the names in `RoleRenamesHandover` and `RetiredRolesHandover`.
- **`auth.role-keys-from-code-defaults` waits for an operator** on `/Debug/Backfills`. It copies the permissions roles hold through `AdminRoles` in code into the table; `AdminRoles` can't be removed before it has run. `RoleKeyDefaultsTests` lists what changed since it was written.
- **The first Admin is made with one database insert**, by design ([setup guide](../../../../docs/adopting-humans.md)).
- **The access matrix behind the info button is written by hand.** Each section lists its own rows in `ISectionAccessMatrix`. They don't follow from the policies, so a policy change needs both.
- **The long sign-in cookie is not a risk to repair.** Access and roles are checked on every request, not read from the cookie.
- **The one-minute wait and the used links are kept in memory.** A restart forgets them.
- **Gmail addresses with dots or plus tags share one wait on signup.** The link still goes to the address as typed.
- **A merged account's id is never followed to its survivor** when a link is checked or a role is given.
- **Survey and unsubscribe links are not sign-in links.** They can be used again.

## Reference

- [Routes](routing.md): pages and actions
- [Data model](data-model.md): tables and fields
- [Adding a sign-in provider](features/authentication.md#adding-a-sign-in-provider): the steps
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
