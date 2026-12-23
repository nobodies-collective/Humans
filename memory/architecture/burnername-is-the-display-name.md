---
name: "A person is shown by burner name, through `<vc:human>`"
description: "HARD RULE. A person's name renders only through `<vc:human>` with its profile-popup link (HUM0041); never `DisplayName` or a name string in a view model."
---

Render people with `<vc:human>`, `<vc:profile-card>` or `<vc:human-summary>`. Pass the user id, never a name string beside it. In code the accessor is `UserInfo.BurnerName`, with no `DisplayName` fallback.

Keep the popup link. The only no-link values are `InsideControl` and `Kiosk`; another needs Peter's OK.

**Exceptions:** audit snapshots that freeze a name with no paired id; legal names for SEPA payees and Holded documents, because the bank rejects a payee that doesn't match; `DisplayName` in the GDPR export, debug screens and `UserRepository` labels.

**Why:** a copied name goes stale on rename and leaks the legacy field.
