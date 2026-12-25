<!-- freshness:triggers
  src/Sections/Humans.Google/**
  src/Sections/Humans.Google/Contracts/**
-->
<!-- freshness:flag-on-change
  Google account, resource-management or recipient journeys described below.
-->

# Workspace Account Provisioning

Managed @nobodies.team accounts are provisioned where a person's work needs one. [Google's invariants](../Google.md#invariants) own who may provision and where credentials go. The detailed [rules](#rules) are below.

## User Stories

### US-32.1: Provision a needed organisational account

As an authorized user administrator or team coordinator, I provision an account for a person whose role needs organisational email or access to others' personal data, after explaining the account responsibilities.

### US-32.2: Receive initial credentials

As the recipient, I receive the new account's username and temporary password at my personal recovery address so I can sign in, change the password and set up two-step verification. If delivery could not be queued, the in-app notice directs me to an administrator for help.

### US-32.3: Link an existing account

As an Admin, I find the person behind an unlinked Workspace account and link them, without sending new credentials for an account they already use.

### US-32.4: Inspect two-step verification readiness

As an Admin, I see active accounts missing 2FA enrollment and filter to that set so I can address access problems before someone is locked out.

### US-32.5: Inspect recovery email

As an Admin, I review each account's recovery address and spot missing recovery channels before the person needs them.

### US-32.6: Reset and deliver a password

As an Admin helping someone who lost access, I reset their password, copy the one-time displayed credentials and acknowledge secure delivery before closing the modal.

### US-32.7: Recover an account without enrolled 2FA

As an Admin helping a locked-out person who has not enrolled in 2FA, I request a password reset plus one backup code and deliver both with the enrollment guide. If backup-code generation fails after the password reset, I still receive the new password and the warning about the incomplete recovery.

## Rules

### Creating an account

- An account is granted when a role requires one or the person handles others' personal data. It is not a default benefit or a self-service request.
- Before provisioning, the operator explains to the person that 2FA is required, that the account becomes their primary one for Humans and Google access, and that they will run a personal and an organisational mailbox side by side. The screens do not say this.
- A username has at most 64 characters, no leading, trailing or repeated periods, and is not `abuse` or `postmaster`. For a member's account, accents are removed and German letters are spelled out (`ä` becomes `ae`, `ß` becomes `ss`).
- An account that was merged away or deleted cannot be given an address.
- Google requires a new password at first sign-in and after every reset.
- If the credentials email could not be queued, or there is no personal address, the account still exists. The operator and the member are told to ask an Admin for a password reset. The password is not stored for a later attempt.

### Recovering an account

- Only an Admin links, suspends, reactivates or resets accounts.
- The combined recovery asks Google for the live 2FA state before it changes anything, and audits a refusal. If that check fails, nothing changes.
- If the password reset fails, no backup code is requested. If only the backup code fails, the Admin still gets the new password, with a warning.
- Only the first backup code is shown. Issuing codes replaces all of the account's earlier ones.
- Credentials are shown once. The Admin must confirm secure delivery before closing them.

## Related Features

[Email management](../../../Humans.Users/Docs/features/preferred-email.md) describes the person's address choices. [Email Outbox](../../../Humans.Email/Docs/features/email-outbox.md) describes message delivery; [Google resource integration](google-integration.md) covers access to collaboration resources.
