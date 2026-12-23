<!-- freshness:triggers
  src/Sections/Humans.Users/**
  src/Sections/Humans.Users.Contracts/**
  src/Humans.Base/Users/**
  src/Humans.Web/Controllers/AccountController.cs
  src/Sections/Humans.Shifts/Controllers/ShiftProfileController.cs
  src/Humans.Analyzers/UserEmailLegacyFieldAnalyzer.cs
  src/Humans.Analyzers/IdentityFindByEmailAnalyzer.cs
  tests/Humans.Analyzers.Tests/UserEmailLegacyFieldAnalyzerTests.cs
  tests/Humans.Analyzers.Tests/IdentityFindByEmailAnalyzerTests.cs
  tests/Humans.Web.Tests/Services/Gdpr/GdprExportDependencyInjectionTests.cs
  tests/Humans.Users.Tests/Architecture/UserArchitectureTests.cs
-->
<!-- freshness:flag-on-change
  User entity surface, OAuth-vs-magic-link provisioning, the Identity-framework exception, the Profile data model, contact-field visibility tiers, UserInfo caching/invalidation, GDPR contributor wiring, and merge/duplicate flows — review when Humans.Users services/entities/controllers/views change.
-->

# Users

## Purpose

Users is the register of people. It knows who each human is, how they sign in, which email addresses are theirs, what they have told us about themselves, and whether their account may use the app. Every other section asks Users who a person is.

**What good looks like.** One person has one account, however they arrived: Google, an emailed link, a ticket or a mailing list. They decide who sees their contact details. Members can find and recognise each other by burner name. Leaving is easy, and somebody who was erased stays gone.

**Deliberate choices.** We show burner names; legal names stay with the member and the few roles that need them. Contact details have no default audience. Two accounts of one person are merged by proving control of both, not by asking an admin. Deletion waits some weeks, so it can be undone. We never ask for a birth year.

**Out of scope.** Consent (Consent), Colaborador and Asociado (Governance), roles and sign-in links (Auth), message preferences (Email), food answers (Cantina), IBANs (Finance), Workspace addresses (Google), event attendance (Tickets), and the export and deletion pages (Gdpr).

## Invariants

### Account access

- **Users-1.** The [shared account access rule](../../../../docs/architecture/design-rules.md#account-access) applies.
- **Users-2.** Everyone can edit their own profile, email addresses and medical conditions whatever their account state, unless the account is erased or merged away.
- **Users-3.** By hand, only the person, a Users Admin or an Admin can change someone's email addresses, and only an Admin can add or confirm one without the emailed link.
- **Users-4.** Someone still signed in to an erased or merged-away account reaches only the account-status page and pages open to the public.

### Signing in and email addresses

- **Users-5.** A confirmed address belongs to one account only, and the gmail.com and googlemail.com forms of it count as the same address.
- **Users-6.** Signing in never moves an address from one account to another; two accounts of one person are merged instead.
- **Users-7.** Google signs someone in to an existing account by matching the address only when Google says that address is verified. An unverified provider address is added as a pending plain email and goes through the normal emailed confirmation; it never replaces or verifies an existing address.
- **Users-8.** Using Google while already signed in links that Google login to the current account and never switches accounts; it is refused if another account has the login or has confirmed its address.
- **Users-9.** The text of a saved address changes only when the Google account linked to it signs in with a new address; every other route adds or removes addresses.

### Deleting and erasing

- **Users-10.** An account is erased only after the grace period and any ticket hold have both passed, and the person is always shown the later of the two dates; the only shortcut is an Admin purge, which never runs in production.
- **Users-11.** A deletion request and the loss of all teams and roles happen together or not at all.
- **Users-12.** Account export and erasure follow the [shared personal data rules](../../../../docs/architecture/design-rules.md#personal-data).
- **Users-13.** An erased person's confirmed addresses never come back through a sign-up, a Google sign-in, an import, an added address or an admin, until an Admin takes the address off the erased list.
- **Users-14.** Nobody can use the sign-in page to find out whether someone else's address was erased: the link is always sent, and only someone who controls the address is told.
- **Users-15.** An account row is emptied, never deleted, so history still points at something; the one exception is a sign-up that fails part-way.
- **Users-33.** Someone who signed up themselves and never finished gets two reminders and a final warning before the app requests their deletion, however old the account is. Signing in, or cancelling that deletion, starts the count over.
- **Users-34.** Once somebody has filled in their names and signed what the Volunteers team requires, they are never reminded or deleted for being unfinished, not even when a new document version comes out.
- **Users-35.** An account that came from an import, or that was already here when an import matched it, is never reminded or deleted for being unfinished. Neither is a fake account, or someone with no verified email address to warn.

### Merging accounts

- **Users-16.** A merged-away account can never sign in again, and its history shows under the surviving account.
- **Users-17.** Looking up a merged-away account gives the surviving one, and whatever happens next (a write, a message, an audit entry) is done to the survivor.
- **Users-18.** An erased or already merged account cannot take part in a merge, on either side.
- **Users-19.** A merge that stops part-way leaves the old account usable and is recorded in the audit log; merging the same two accounts again finishes it.

### What others can see

- **Users-20.** A profile shows each contact field and confirmed address only to the audience its owner chose ([levels](features/contact-fields.md#who-sees-what)); the owner, the Board, Admins, Teams Admins and Consent Admins see all of them except addresses left hidden.
- **Users-21.** Nobody's contact detail is shared by default: a contact field cannot be saved without choosing an audience, and an address with no valid audience stays hidden.
- **Users-22.** Any active member can see another's burner name, photo, city and teams, suspended and unapproved people included; admin notes, suspension reasons and consent status stay with admin roles.
- **Users-23.** Only the member, the Board and Admins can read a member's medical conditions, and every time someone else reads them the member can see who did.
- **Users-24.** Pictures of people are served by Humans itself, never loaded from another company.
- **Users-25.** Location and camera details are removed from every profile picture on upload.
- **Users-26.** A picture that was removed or erased is never shown again, even if its file is still on disk.

### Finding people

- **Users-27.** Finding a person works the same everywhere: one search, one picker, best match first and then by burner name.
- **Users-28.** Only a Users Admin, the Board or an Admin can search legal names, private contact details and unshared addresses; at the gate, staff can also find a ticket by legal name, but are shown only the name on the ticket. Nobody can search emergency contacts, notes or medical conditions.
- **Users-29.** A picker that accepts email finds a person by an unshared address only when the whole confirmed address is typed, and shows nothing about them the viewer could not already see.
- **Users-30.** Rejected, erased and merged-away accounts, and accounts without a profile, never appear in people search; only the admin list can still show them.

### Profile

- **Users-31.** A profile edit that is refused changes nothing, not even the valid parts.
- **Users-32.** Humans keeps a birthday (day and month), never a year or a date of birth, and calls it a birthday.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Anyone | Sign up or sign in with Google or an emailed link. See profile pictures by address, and the short card of a coordinator whose team publishes its coordinators |
| Any signed-in person whose account is not erased or merged away | View and edit their own profile, addresses, contact fields, picture and medical conditions, merge two accounts they control, and see who read their medical conditions |
| Active member | Search for people, see profiles, popovers, the birthday calendar and the map, and message someone |
| Coordinator, or a role that approves shift signups | On someone else's profile, also see the messages sent to them through Humans |
| Users Admin, Board, Admin | See the human list and each person's admin page, their addresses and preferred language included |
| Users Admin, Admin | Suspend, unsuspend, reject a signup, change someone's addresses, and set after how many days unfinished signups are reminded and deleted |
| Teams Admin, Board, Admin | On a profile, see the legal name, emergency contact and notes to the Board. A Consent Admin sees the same for someone in the consent review |
| Board, Admin | Read medical conditions, which is always recorded |
| Admin | Add or confirm an address without the link, merge two accounts, start a deletion for someone, take an address off the erased list, repair email problems. Outside production: purge an account |
| Import (Tickets, MailerLite) | Find or create an account by email address |

The rules per page are in [`authorization.md`](authorization.md).

## Negative Access Rules

- An ordinary member **cannot** see another member's legal name, emergency contact, notes to the Board or preferred language.
- A Users Admin **cannot** read medical conditions.
- The Board **cannot** suspend anyone or change anyone's addresses; it can only look.
- Nobody **can** open a suspended member's profile page, or find them in the birthday calendar or on the map.
- Someone whose account is not Active **cannot** look at other people, message them or use an admin page, whatever role they hold.
- A member who messages someone through Humans **cannot** see that person's address from it.
- An admin **cannot** link a Google login for someone else; only the person can, from their own session.
- An Admin **cannot** purge their own account, and nobody **can** purge in production.
- Nobody **can** delete an account's primary address, its last confirmed address, or an address a ticket depends on. Unlinking a Google login checks only that another confirmed address remains, and takes the login's address with it.

## Concepts

- **Account state**: where the account is in [its life](features/account-lifecycle.md), such as Active, Suspended or Bare (names missing).
- **Burner name**: the name shown everywhere. **Legal name**: first and last name, kept private.
- **Address**: an email address on an account. It is **confirmed** once its owner proved it is theirs, and the **primary** one receives our mail.
- **Imported contact**: an account made from a ticket or mailing list whose owner has not signed in yet.
- **Merge**: folding one account into another. The **survivor** remains; the **merged-away** account only points to it.
- **Erasing**: emptying an account for good when a deletion falls due. A **purge** is the same at once, for test hosts.
- **Erased list**: one-way fingerprints of erased people's addresses.
- **Ticket hold**: the extra wait before deletion while someone has a ticket for an event.
- **Fake account**: an account that is not a person, such as the gate terminal. Queues and counts of people skip it.

## Triggers

- **A suspension**, by an admin or for missing consents, is audited and the person is told in the app; for missing consents they are also emailed. The consent sweep runs every night.
- **Lifting a suspension** is audited and clears the notice. Signing the missing consents lifts a consent suspension, never one by an admin.
- **A deletion request** ends all teams and roles at once and emails the date and a cancel link. Both the request and who made it are audited.
- **Every night** due deletions are carried out: the account is erased, audited without a name, and a last email goes out. A ticket taken after the request moves the date, which is audited.
- **Every morning** unfinished signups get the [reminder, warning or deletion request](features/account-lifecycle.md#unfinished-signups) that is due. Each one is emailed and audited.
- **A merge** is audited, finished or not. When someone merges their own accounts, every confirmed address of both gets a notice.
- **Two accounts sharing an address** are flagged once in the audit log when an Admin opens the merge page.
- **Changes to an address** by a member, an admin or a Google sign-in are audited. Confirming through the emailed link is not, unless it merges two accounts.
- **Also audited**: a new imported contact, reading medical conditions (seeing only that something is on file is not), and taking an address off the erased list, by fingerprint and never by address.

## Architecture

**Owning services:**

- Accounts: `UserService` (all storage, export, erasure), `CachingUserService` (cache in front of it), `AccountProvisioningService` (new accounts), `ExternalLoginService` (Google sign-in), `UserSignInService`, `HumanLifecycleService` and `NonCompliantMemberSuspension` (suspensions), `AccountDeletionService`, `UnfinishedSignupService` (reminders to finish), `AccountMergeService`, `DuplicateAccountService`, `ErasedAddressService`
- Profiles: `ProfileEditorService`, `ProfileService` (pictures), `ContactFieldService`, `MedicalConditionsService`
- Addresses: `UserEmailService`, `EmailConfirmationService`, `EmailProblemsService`

**Owned tables:** `users`, `user_claims`, `user_logins`, `user_tokens`, `roles`, `user_roles`, `role_claims`, `user_emails`, `user_profiles`, `user_contact_fields`, `user_profile_languages`, `user_volunteer_history_entries`, `user_account_merge_requests`, `user_signup_reminders`, `user_signup_reminder_settings`, `erased_addresses`
**Caching:** every account with its profile and addresses is held in memory as `UserInfo`, the only cache. Medical conditions are left out of it.

| Public interface | For |
|---|---|
| `IUserService` | Every section: who is this, who has this address, find a person |
| `IUserEmailService` | Auth, Google, MailerLite, Tickets: a person's addresses |
| `IUserWrite` | Shell, Onboarding, Tickets: language, sign-in time, rejection, fake accounts |
| `IAccountProvisioningService` | Shell, Tickets, MailerLite: find or create an account |
| `IAccountDeletionService` | Gdpr, Onboarding: request or cancel a deletion |
| `IHumanLifecycleService` | Consent, Onboarding: suspend and restore |
| `IProfileEditorService`, `IContactFieldService` | Onboarding and Development: save a profile and its contact fields |
| `IUserSignInService`, `IExternalLoginService` | Shell, Tickets, Development: signing in |
| `IUserMerge` | Implemented by every section with rows per person, to move them in a merge |
| `IUserEmailLock`, `IUserEmailRemovalListener` | Implemented by Tickets, to keep an address on its account, and by Google, to drop one that left |

What the code does on purpose, and a change could easily break:

- **Only Users touches ASP.NET Identity** (`UserManager`, `SignInManager`), and it never looks people up by Identity's own email. Its role tables decide nothing; roles are Auth's.
- **`User.Email` is computed** from the loaded addresses and is null when they are not loaded. Read `UserInfo`, and put new facts about a person there.
- **A merge has no transaction, and its order matters.** Every section moves its rows, then the pending address is settled, and the old account is closed last. Every `IUserMerge` must be safe to run twice.
- **Erasing goes section by section, Users last.** A failure leaves the deletion due, so the next night retries all of it.
- **A hard delete of an account would orphan rows everywhere**: user ids in other sections have no foreign key.
- **Raw reads return merged-away and erased accounts as stored**, and `GetUserInfosAsync` keeps erased ones so names read "Deleted User". Whoever acts on people checks `IsTombstone`.
- **`[InternalContract]` methods check nothing.** `UsersCaller` checks who is calling and treats a merged-away session as the survivor.
- **A confirmed `@nobodies.team` address always becomes the primary one** when the primary is repaired. No database index guards the primary, so the service does.
- **Unlinking a Google login removes the login first, then the address.** If the first step fails, nothing changes.
- **Gmail spellings.** Matching addresses against Google treats dots and a `+tag` as the same mailbox. Account lookup at sign-in does not; the erased list does, with a fixed prefix that can never change.
- **The issue queue is still called `Profiles`**, because stored issues carry that name.

## Reference

- [Data model](data-model.md): tables and fields
- [Routes](routing.md)
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Accounts: [lifecycle, deletion and merging](features/account-lifecycle.md), [imported contacts](features/contact-accounts.md), [email addresses](features/preferred-email.md), [primary email recovery](features/email-flag-violations-remediation.md)
- Profiles: [profiles](features/profiles.md), [contact fields](features/contact-fields.md), [pictures and birthdays](features/profile-pictures-birthdays.md), [burner-name warning](features/burner-name-collision-warning.md)
- Finding people: [search](features/user-search-overhaul.md), [picker rows](features/profile-search-detail.md), [public coordinator card](features/public-coordinator-popover.md)
