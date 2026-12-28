<!-- freshness:triggers
  src/Sections/Humans.Auth/**
  src/Sections/Humans.Users/Services/ExternalLoginService.cs
  src/Humans.Web/Controllers/AccountController.cs
  src/Humans.Web/Extensions/SignInProviderExtensions.cs
-->
<!-- freshness:flag-on-change
  Authentication use cases: Google sign-in, first-sign-in account setup and temporal role assignments. Functional rules live in Auth.md.
-->

# Authentication and account access use cases

Humans need to sign in without an organizational Google account or another password to manage. Google sign-in and emailed sign-in links provide alternative ways into the same account.

[Auth.md](../Auth.md) owns the rules for signing in, access and system roles; [routes](../routing.md) lists the pages. [Users.md](../../../Humans.Users/Docs/Users.md) owns accounts and profiles. [Sign-in link use cases](sign-in-link-auth.md) cover the email-based journeys.

## US-1.1 — Google sign-in

As a prospective or existing human, I want to sign in using my Google account so I do not need to manage another set of credentials.

## US-1.2 — First-sign-in setup

As a new human signing in for the first time, I want my account created and to be guided through setup so I can start participating.

## US-1.3 — System role tracking

As an Admin, I want to assign roles with validity periods and a reason so I can manage temporary responsibilities and retain their history.

## Adding a sign-in provider

Any provider with an ASP.NET Core authentication handler works (Facebook, Microsoft, Auth0 or Keycloak through OpenID Connect, …). Everything after the handler is provider-neutral: the callback matches the person by the provider's email claim and, when the provider has verified that address, records the provider name and key on the email row.

1. Add the handler's NuGet package to `Humans.Web` (for example `Microsoft.AspNetCore.Authentication.OpenIdConnect`).
2. In `AddSignInProviders`, copy the Google block: read the credentials with `ReadCredentials(configuration, registry, "<Provider>")`, call the handler's `Add…` method only when they are set, and set `Events.OnRemoteFailure = ReturnToLoginOnFailureAsync`. The scheme name is what members see on the buttons, unless the handler sets a `DisplayName`.
3. Make sure the handler maps the `email` claim. To let the provider sign in to an existing account that matches by email, it must also emit `email_verified` (OpenID Connect providers do; Google needs the `MapJsonKey` line). Without it the provider can still sign up new people and sign in accounts it is already linked to.
4. Register the handler's callback URL with the provider (`https://<your-host>` plus its `CallbackPath`: `/signin-google`, `/signin-facebook`, `/signin-oidc`; give each OpenID Connect provider its own scheme name and path), and set the two settings. The login button, link-account card and `/Admin` counter pick it up with no other change.
