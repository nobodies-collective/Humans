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

**Deliberate choices.** We show burner names; legal names stay with the member and the few roles that need them. Contact details have no default audience. A member merges two accounts of their own by proving control of both; an Admin can also merge them. Deletion waits some weeks, so it can be undone. We never ask for a birth year.

**Out of scope.** Consent (Consent), Colaborador and Asociado (Governance), roles and sign-in links (Auth), message preferences (Email), food answers (Cantina), IBANs (Finance), Workspace addresses (Google), event attendance (Tickets), and the export and deletion pages (Gdpr).

## Invariants

- **Users-59.** Members are shown by burner name; only the roles that need a legal name see it.
- **Users-5.** A confirmed address belongs to one account only.
- **Users-13.** An erased person's address cannot be used again until an Admin takes it off the erased list.
- **Users-15.** An account is only ever emptied, never deleted, so that old records still point at something.
- **Users-16.** After a merge the surviving account has everything that matters, and changing the old one is an error.
- **Users-20.** A profile shows each contact field and confirmed address only to the audience its owner chose.
- **Users-22.** Active members can see each other's burner name, photo, city and teams.
- **Users-37.** Only admin roles see suspension reasons and consent status.
- **Users-23.** Only the member, the Board and Admins can read a member's medical conditions, and the member sees who did.
- **Users-24.** Pictures of people are served by Humans itself, never loaded from another company.
- **Users-25.** Location and camera details are removed from every profile picture on upload.
- **Users-28.** Only admins can search people by legal name or private contact details.
- **Users-32.** Humans keeps only the day and month of a birthday.
- **Users-34.** Once we've checked a member's legal name, changing it needs our OK.
- **Users-21.** Contact details are shared with nobody until their owner chooses who sees them.
- **Users-27.** Finding a person works the same everywhere: one search, one picker.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Anyone | Sign up or sign in with Google or an emailed link. See profile pictures by address, and the short card of a coordinator whose team publishes its coordinators |
| Any signed-in person whose account is not erased or merged away | View and edit their own profile, addresses, contact fields, picture and medical conditions, merge two accounts they control, and see who read their medical conditions |
| Active member | Search for people, see profiles, popovers, the birthday calendar and the map, and message someone |
| Coordinator, or a role that approves shift signups | On someone else's profile, also see the messages sent to them through Humans |
| Users Admin, Board, Admin | See the human list and each person's admin page, their addresses and preferred language included |
| Users Admin, Admin | Suspend, unsuspend, reject anyone, and change someone's addresses |
| Consent Admin, Board, Admin | Approve or decline a legal name change, and ask a member to fix their legal name |
| Teams Admin, Board, Admin | On a profile, see the legal name, emergency contact and notes to the Board. A Consent Admin sees the same for someone in the consent review |
| Board, Admin | Read medical conditions, which is always recorded |
| Admin | Add or confirm an address without the link, merge two accounts, start a deletion for someone, take an address off the erased list, repair email problems. Outside production: purge an account |
| Import (Tickets, MailerLite) | Find or create an account by email address |

The rules per page are in [`authorization.md`](authorization.md).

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

None.

## Architecture

**Owning services:**

- Accounts: `UserService` (all storage, export, erasure), `CachingUserService` (cache in front of it), `AccountProvisioningService` (new accounts), `ExternalLoginService` (Google sign-in), `UserSignInService`, `HumanLifecycleService` and `NonCompliantMemberSuspension` (suspensions), `AccountDeletionService`, `AccountMergeService`, `DuplicateAccountService`, `ErasedAddressService`
- Profiles: `ProfileEditorService`, `ProfileService` (pictures), `LegalNameService` (the lock and its requests), `ContactFieldService`, `MedicalConditionsService`
- Addresses: `UserEmailService`, `EmailConfirmationService`, `EmailProblemsService`

**Owned tables:** `users`, `user_claims`, `user_logins`, `user_tokens`, `roles`, `user_roles`, `role_claims`, `user_emails`, `user_profiles`, `user_contact_fields`, `user_profile_languages`, `user_volunteer_history_entries`, `user_account_merge_requests`, `user_legal_name_requests`, `erased_addresses`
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
- **`[InternalContract]` methods check nothing.** `UsersCaller` checks who is calling.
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
