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

### Account access

- **Users-2.** Everyone with their names filled in can edit their own profile, email addresses and medical conditions, also while suspended, rejected or waiting for deletion.
- **Users-3.** Only the member, a Users Admin or an Admin can change that member's email addresses by hand.
- **Users-42.** Only an Admin can add or confirm an address by hand without the emailed link.
- **Users-43.** Making an @nobodies.team account adds that address as confirmed (Google-19).
- **Users-4.** Someone still signed in to an erased or merged-away account reaches only the account-status page and pages open to the public.

### Signing in and email addresses

- **Users-5.** A confirmed address belongs to one account only.
- **Users-44.** The gmail.com and googlemail.com forms of an address count as the same address.
- **Users-6.** Signing in never moves an address from one account to another.
- **Users-7.** An address that the sign-in provider (such as Google) has not verified is added as an ordinary pending address and goes through the normal emailed confirmation.
- **Users-45.** An address that the sign-in provider has not verified never replaces or confirms an existing address.
- **Users-8.** Using Google while already signed in links that Google login to the current account and never switches to another account.
- **Users-46.** A Google login cannot be linked to an account when another account has that login or has confirmed its address.
- **Users-9.** The text of a saved address changes only when the Google account linked to it signs in with a new address; every other route adds or removes addresses.

### Deleting and erasing

- **Users-10.** An account waiting for deletion is erased once both the grace period and any ticket hold have passed.
- **Users-47.** A member waiting for deletion is shown the later of two dates: the end of the grace period or the end of the ticket hold.
- **Users-11.** A deletion request and the loss of all teams and roles happen together or not at all.
- **Users-13.** An erased person's confirmed addresses never come back through a sign-up, a Google sign-in, an import, an added address or an admin, until an Admin takes the address off the erased list.
- **Users-14.** Nobody can use the sign-in page to find out whether someone else's address was erased: the link is always sent, and only someone who controls the address is told.
- **Users-15.** An account is only ever emptied, never deleted, so that old records still point at something, except when a sign-up fails part-way.

### Merging accounts

- **Users-16.** A merged-away account can never sign in again.
- **Users-48.** The history of a merged-away account shows under the surviving account.
- **Users-17.** Looking up a merged-away account gives the surviving one.
- **Users-40.** A write, message or audit entry meant for a merged-away account goes to the surviving one, with one exception (Users-41).
- **Users-41.** Giving a system role, such as Tickets Admin, to a merged-away account is refused.
- **Users-18.** An erased or already merged account cannot take part in a merge, on either side.
- **Users-19.** A merge that stops part-way leaves the old account usable.
- **Users-49.** Merging the same two accounts again finishes a merge that stopped part-way.

### What others can see

- **Users-20.** A profile shows each contact field and confirmed address only to the audience its owner chose ([levels](features/contact-fields.md#who-sees-what)).
- **Users-38.** The owner, the Board, Admins, Teams Admins and Consent Admins see all contact details on a profile except hidden addresses.
- **Users-39.** The admin page shows every address, hidden ones included, to Users Admin, Board and Admin.
- **Users-21.** A contact field cannot be saved without choosing an audience.
- **Users-50.** An address with no valid audience stays hidden.
- **Users-22.** Any active member can see another's burner name, photo, city and teams, also when the Consent Admin has not cleared that person yet.
- **Users-35.** A profile names a hidden team only to those who may see that team (Teams-10).
- **Users-36.** Members see only a suspended person's burner name and photo, on the profile card and in search.
- **Users-37.** Only admin roles see admin notes, suspension reasons and consent status.
- **Users-23.** Only the member, the Board and Admins can read a member's medical conditions.
- **Users-51.** Every time someone else reads a member's medical conditions, the member can see who did.
- **Users-24.** Pictures of people are served by Humans itself, never loaded from another company.
- **Users-25.** Location and camera details are removed from every profile picture on upload.
- **Users-26.** A picture that was removed or erased is never shown again, even if its file is still on disk.

### Finding people

- **Users-27.** Every place that finds a person uses the same search and the same picker.
- **Users-52.** People found by a search are listed best match first, and then by burner name.
- **Users-28.** Only Users Admin, Board and Admin can search people by legal name, private contact details or unshared addresses.
- **Users-53.** Gate staff can search tickets by legal name, and see the name on the ticket.
- **Users-54.** Nobody can search people by emergency contacts, notes or medical conditions.
- **Users-29.** A picker that accepts email finds a person by an unshared address only when the whole confirmed address is typed.
- **Users-55.** A picker that finds a person by an unshared address shows nothing about them that the viewer could not already see.
- **Users-30.** Rejected, erased and merged-away accounts, and accounts without a profile, never appear in people search; only the admin list can still show them.

### Profile

- **Users-31.** A profile edit that is refused changes nothing, not even the valid parts.
- **Users-32.** Humans keeps only the day and month of a birthday, never a year or a date of birth.
- **Users-56.** In the app, a person's day and month of birth are called a birthday.
- **Users-33.** A new or changed legal first or last name has at least two letters, or one character in a script without capitals, such as Chinese.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Anyone | Sign up or sign in with Google or an emailed link. See profile pictures by address, and the short card of a coordinator whose team publishes its coordinators |
| Any signed-in person whose account is not erased or merged away | View and edit their own profile, addresses, contact fields, picture and medical conditions, merge two accounts they control, and see who read their medical conditions |
| Active member | Search for people, see profiles, popovers, the birthday calendar and the map, and message someone |
| Coordinator, or a role that approves shift signups | On someone else's profile, also see the messages sent to them through Humans |
| Users Admin, Board, Admin | See the human list and each person's admin page, their addresses and preferred language included |
| Users Admin, Admin | Suspend, unsuspend, reject anyone, and change someone's addresses |
| Teams Admin, Board, Admin | On a profile, see the legal name, emergency contact and notes to the Board. A Consent Admin sees the same for someone in the consent review |
| Board, Admin | Read medical conditions, which is always recorded |
| Admin | Add or confirm an address without the link, merge two accounts, start a deletion for someone, take an address off the erased list, repair email problems. Outside production: purge an account |
| Import (Tickets, MailerLite) | Find or create an account by email address |

The rules per page are in [`authorization.md`](authorization.md).

## Negative Access Rules

- An ordinary member **cannot** see another member's legal name, emergency contact, notes to the Board or preferred language.
- A Users Admin **cannot** read medical conditions.
- The Board **cannot** suspend anyone.
- The Board **cannot** change anyone's addresses.
- Nobody **can** open a suspended member's profile page, or find them in the birthday calendar or on the map.
- Someone whose account is not Active **cannot** look at other people, message them or use an admin page, whatever role they hold.
- A member **cannot** see someone's address by sending them a message through Humans.
- An admin **cannot** link a Google login for someone else; only the person can, from their own session.
- An Admin **cannot** purge their own account.
- Nobody **can** purge an account in Production.
- Nobody **can** delete an account's primary address, its last confirmed address, or an address a ticket depends on.
- Nobody **can** unlink a Google login when no other confirmed address would remain.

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

- **A suspension** is audited, whether by an admin or for missing consents.
- **A suspension** is told to the person in the app, and also by email when it is for missing consents.
- **Lifting a suspension** is audited.
- **Lifting a suspension** clears the notice about the suspension.
- **Signing the missing consents** lifts a suspension for missing consents, but not a suspension that an admin gave.
- **A deletion request** ends all the person's teams and roles at once.
- **A deletion request** sends the person an email with the deletion date and a cancel link.
- **A deletion request** is audited, together with who made it.
- **Every night** the accounts whose deletion is due are erased.
- **Erasing an account** is audited without the person's name.
- **Erasing an account** sends the person one last email.
- **A ticket taken after a deletion request** moves the deletion date.
- **Moving a deletion date because of a ticket** is audited.
- **A merge** is audited, finished or not.
- **Merging one's own two accounts** sends a notice to every confirmed address of both accounts.
- **Two accounts sharing an address** are flagged once in the audit log when an Admin opens the merge page.
- **A change to an address** by a member, an admin or a Google sign-in is audited.
- **Confirming an address through the emailed link** is not audited, unless it merges two accounts.
- **Making a new imported contact** is audited.
- **Reading someone's medical conditions** is audited, but seeing only that something is on file is not.
- **Taking an address off the erased list** is audited by fingerprint, never by address.
- **Unlinking a Google login** also removes the login's address, even if it is the primary one or a ticket depends on it.

## Architecture

**Owning services:**

- Accounts: `UserService` (all storage, export, erasure), `CachingUserService` (cache in front of it), `AccountProvisioningService` (new accounts), `ExternalLoginService` (Google sign-in), `UserSignInService`, `HumanLifecycleService` and `NonCompliantMemberSuspension` (suspensions), `AccountDeletionService`, `AccountMergeService`, `DuplicateAccountService`, `ErasedAddressService`
- Profiles: `ProfileEditorService`, `ProfileService` (pictures), `ContactFieldService`, `MedicalConditionsService`
- Addresses: `UserEmailService`, `EmailConfirmationService`, `EmailProblemsService`

**Owned tables:** `users`, `user_claims`, `user_logins`, `user_tokens`, `roles`, `user_roles`, `role_claims`, `user_emails`, `user_profiles`, `user_contact_fields`, `user_profile_languages`, `user_volunteer_history_entries`, `user_account_merge_requests`, `erased_addresses`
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
