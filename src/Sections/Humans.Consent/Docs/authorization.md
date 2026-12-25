# Consent — Authorization

| Controller | Scope | Roles | Source |
|---|---|---|---|
| `AdminLegalDocumentsController` | Class | `Board, Admin` | `PolicyNames.BoardOrAdmin` (`/Legal/Admin` — Documents CRUD, Archive, Sync, Versions/Summary all inherit); the writes check `Board, Admin` again in `ConsentCaller` |
| `ConsentReviewQueueController` | Class | `ConsentAdmin, Board, Admin` | `PolicyNames.ReviewQueueAccess` (`/Consent/ReviewQueue`, its detail page and the name check at `/Consent/ReviewQueue/Names`) |
| `ConsentReviewQueueController.Clear` / `.BulkClear` / `.Flag` / `.Reject` | Action | `ConsentAdmin, Board, Admin` | `PolicyNames.ConsentAdminBoardOrAdmin`; Clear, BulkClear and Flag check the same roles again in `ConsentCaller` |
| `HoldListController` | Class | `Admin` | `PolicyNames.AdminOnly` (`/Consent/HoldList`); every read and write checks Admin again in `ConsentCaller` |
| `ConsentController` | Class | `[Authorize]` (authenticated) | `[AllowBeforeActiveMembership]` — the consent wall is reachable before admission |
| `LegalController` | Class | `AllowAnonymous` | — |
| `MyDataController` | Class | `[Authorize]` (authenticated) | `Index` carries `[AllowBeforeActiveMembership]` (the caller's own My Data page at `/Consent/MyData`; never takes a user id) |

## User parts

| Component | Slot | Who sees it | Enforcement |
|---|---|---|---|
| `ConsentReviewCardViewComponent` (consent check, rejection) | `UserPartSlots.AdminDetail` | `Admin` view mode on `/Users/Admin/{id}`: `UsersAdmin, Board, Admin` (the host page's policy) | in-component view-mode check + host policy |
| `RejectionReasonViewComponent` | `UserPartSlots.AccountStatus` | The member themself, on their own account-status wall, only while Rejected | `Self` view mode; the Gdpr host renders the slot for `UserState.Rejected` only |

## Policies registered here

| Policy | Roles | Consumed by |
|---|---|---|
| `PolicyNames.ConsentAdminBoardOrAdmin` | `ConsentAdmin, Board, Admin` | the review queue's `Clear`, `BulkClear`, `Flag` and `Reject` actions (`ConsentReviewQueueController`); registered in `Section.cs` because the role is Consent's |
