---
name: "Every credential carries its setup instructions"
description: "Registering a sensitive setting, or adding a call to a vendor client: the section's `CredentialSetup` lists every scope the code needs, and it shows on `/Debug/Configuration`."
---

The section whose client uses a credential writes its `CredentialSetup` (`<Vendor>Credentials.cs`): where to make it, every scope and what it is for, which environments carry it, how to check it. Pass it as `setup:` when registering the setting.

- A new vendor call adds its scope in the same PR. Derive the list from the calls, not from what failed last.
- A fact confirmed by neither code nor vendor docs is marked unverified. Never guess a scope name or include a key's value.
- A missing-scope error points at `/Debug/Configuration`.

**Why:** vendors don't report a key's scopes, so replacement keys kept missing some.
