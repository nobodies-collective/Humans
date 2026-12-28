<!-- freshness:triggers
  src/Sections/Humans.Auth/Controllers/**
  src/Humans.Web/Controllers/AccountController.cs
-->
<!-- freshness:flag-on-change
  The sign-in and system-role pages: review when a route is added, renamed or removed.
-->

# Auth routes

Who may use the admin pages: [authorization](authorization.md). The `/Account` pages belong to the Shell and are open to everyone.

| Page | Shows |
|------|-------|
| `/Account/Login` | The sign-in page |
| `/Account/ExternalLoginCallback` | Where a provider sends the person back |
| `/Account/SignInLinkConfirm` | Asks to confirm a login link; opening it uses nothing up |
| `/Account/SignInLinkSignup` | The signup form behind a signup link |
| `/Account/GateSignIn` | The gate terminal's sign-in |
| `/Account/AccessDenied` | Access refused |
| `/Auth/Admin/Roles` | Who holds which system role |
| `/Auth/Admin/{id}/Roles/Add` | Give a member a role |
| `/Auth/Admin/Roles/Permissions?role=` | The permissions each role carries, or the grid for one role |

| Action (POST) | Does |
|---------------|------|
| `/Account/ExternalLogin` | Goes to the chosen provider |
| `/Account/SignInLinkRequest` | Sends a login or signup link |
| `/Account/SignInLink` | Uses the login link and signs in |
| `/Account/CompleteSignup` | Uses the signup link and makes the account |
| `/Account/GateSignIn`, `/Account/Logout` | Signs the gate terminal in; signs out |
| `/Auth/Admin/{id}/Roles/Add`, `/Auth/Admin/{id}/Roles/{roleId}/Revoke` | Gives a role; ends one |
| `/Auth/Admin/Roles/Permissions` | Saves the ticked permissions of a role |
