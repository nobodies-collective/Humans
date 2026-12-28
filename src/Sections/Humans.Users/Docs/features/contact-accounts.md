<!-- freshness:triggers
  src/Sections/Humans.Users/Services/AccountProvisioningService.cs
  src/Sections/Humans.Users/Services/ExternalLoginService.cs
  src/Sections/Humans.Users/Services/UserService.cs
  src/Humans.Web/Controllers/AccountController.cs
  src/Humans.Base/Users/User.cs
  src/Sections/Humans.Users/Data/Configurations/UserConfiguration.cs
-->
<!-- freshness:flag-on-change
  Imported-contact account reuse, first-login stamping or provenance fields may have changed.
-->

# Contact Accounts

Imported mailing-list and ticket contacts have ordinary Identity accounts before they sign in. Claiming the existing account preserves their history and communication preferences rather than creating a second identity.

## User Stories

### US-4: Contact claims account on first login

**As** an imported contact,
**I want** to authenticate and land in my existing account,
**So that** my communication preferences and history are preserved.

**Acceptance criteria:**
- Contact receives a magic link and clicks it → signs into existing account
- Or authenticates via Google OAuth → account linking connects to existing user
- `LastSignInAt` is set on first login
- The account is no longer an unsigned-in imported contact; first login does not itself grant active membership
- Normal onboarding flow begins (profile completion, consent)

## Functional contract

- An import looks for the address on any account, confirmed or not, and treats gmail.com and googlemail.com as the same. A sign-in matches confirmed addresses only.
- When it finds the account, it creates nothing and only fills in where the contact came from, if that was empty.
- Otherwise it makes an account with the address confirmed and an empty profile. An address on the erased list is refused.
- When the address is only on someone else's account and was never confirmed there, an import may replace it: the unconfirmed row is removed and the new account made in one step, or neither. This is audited on both accounts.
- An import that stopped halfway completes the account when it runs again.
- A contact that has not signed in yet has a [source and no last sign-in](../data-model.md#user).

 First sign-in starts the normal [authentication and onboarding journey](../../../Humans.Auth/Docs/features/authentication.md); it does not bypass names or required consents. [Email](../../../Humans.Email/Docs/Email.md) owns communication preferences.
