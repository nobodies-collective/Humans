<!-- freshness:triggers
  src/Sections/Humans.Users/Controllers/**
-->
<!-- freshness:flag-on-change
  The pages and actions of Users: review when a route is added, renamed or removed.
-->

# Users routes

Who may use them: [authorization](authorization.md). Sign-in pages are the Shell's, under `/Account`; export and deletion pages are Gdpr's.

| Page | Shows |
|------|-------|
| `/Profile/Me`, `/Users/Me` | The member's own profile, in two layouts |
| `/Profile/Me/Edit` | The profile form |
| `/Profile/Me/LegalName` | Asks for a change to a locked legal name |
| `/Profile/Me/Medical` | Own medical conditions, and who read them |
| `/Profile/Me/Emails` | Own [email addresses](features/preferred-email.md) and linked logins |
| `/Users/Emails/Confirm?token=` | What the emailed link will do; the button does it |
| `/Profile/{id}`, `/Profile/{id}/Popover` | Someone else's profile, in full or as a card |
| `/Profile/{id}/PublicPopover` | The [public coordinator card](features/public-coordinator-popover.md) |
| `/Profile/Picture?id=` | A profile picture |
| `/Users/Birthdays?month=`, `/Users/Map` | Birthday calendar and map, linked from the dashboard |
| `/Users/Admin`, `/Users/Admin/{id}` | The human list, and one person's admin page |
| `/Profile/{id}/Admin/Emails` | Someone's addresses, for admins |
| `/Users/Admin/AccountMerges?a=&b=` | Accounts to merge, detected or picked by hand, and recent merges |
| `/Users/Admin/ErasedAddresses` | The erased list |
| `/Users/Admin/LegalNames` | Legal name changes to approve, and fixes asked for |
| `/Profile/Admin/EmailProblems` | Addresses and logins that break a rule or cannot receive mail |

| API | Returns |
|-----|---------|
| `/api/profiles/search?q=&scope=&allowEmail=` | [Picker rows](features/profile-search-detail.md) |
| `/api/profiles/by-userid/{userId}` | One picker row |
| `/api/profiles/burner-name-count?name=` | How many others use a [burner name](features/burner-name-collision-warning.md) |

| Action (POST) | Does |
|---------------|------|
| `/Profile/Me/HighContrast` | Sets the black-and-white display |
| `/Profile/Me/Emails/Add`, `/SetPrimary`, `/SetVisibility`, `/Delete`, `/ClearPrimary` | Change own addresses |
| `/Profile/Me/Emails/Link/{provider}`, `/Unlink/{id}`, `/Profile/Me/LinkedAccounts/Unlink` | Link or unlink a login |
| `/Users/Emails/Merge` | Merges two accounts the person controls |
| `/Profile/{id}/Medical/Reveal` | Returns medical conditions and records who asked |
| `/Profile/{id}/Admin/Emails/Add`, `/SetPrimary`, `/SetVisibility`, `/Delete`, `/Unlink/{emailId}`, `/ClearPrimary` | The same changes for someone else |
| `/Profile/{id}/Admin/Emails/AddVerified`, `/Verify` | Adds or confirms an address without the link |
| `/Users/Admin/{id}/Suspend`, `/Unsuspend`, `/Reject` | Change someone's access |
| `/Users/Admin/{id}/RequestDeletion`, `/Purge` | Starts a deletion; erases at once outside production |
| `/Users/Admin/AccountMerges/Merge` | Merges two accounts |
| `/Users/Admin/LegalNames/{reviewId}/Approve`, `/Decline` | Settles a legal name |
| `/Users/Admin/LegalNames/AskForFix/{userId}` | Unlocks a legal name and asks its owner to fix it |
| `/Users/Admin/ErasedAddresses/Check`, `/Remove` | Looks an address up on the erased list; takes it off |
| `/Profile/Admin/EmailProblems/DeleteOrphanEmail` | Deletes an address without an account |
