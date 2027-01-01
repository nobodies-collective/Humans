# LLMs — Authorization

| Controller | Scope | Roles | Source |
|---|---|---|---|
| `LLMsController` | Class | `Board, Admin` | `PolicyNames.BoardOrAdmin` on the class |

`DefaultModel` (POST, family and effort) and `Credit` (POST, monthly credit and reset day) narrow to `PolicyNames.AdminOnly`. No action opts out with `[AllowAnonymous]`.
