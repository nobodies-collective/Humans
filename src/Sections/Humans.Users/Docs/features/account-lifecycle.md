<!-- freshness:triggers
  src/Sections/Humans.Users/Domain/UserStateTransitions.cs
  src/Sections/Humans.Users/Services/AccountDeletionService.cs
  src/Sections/Humans.Users/Services/AccountMergeService.cs
  src/Sections/Humans.Users/Services/EmailConfirmationService.cs
  src/Sections/Humans.Users/Services/HumanLifecycleService.cs
  src/Sections/Humans.Users/Services/UserService.cs
  src/Sections/Humans.Users/Jobs/**
-->
<!-- freshness:flag-on-change
  Which state an account moves to, when a deletion runs, and what a merge keeps: review when a transition, the deletion or the merge changes.
-->

# Account lifecycle, deletion and merging

An account's state alone decides whether its owner reaches the app. This spec says how the state changes, what happens when someone leaves, and how two accounts become one. The rules are in [Users](../Users.md#invariants).

## User stories

### Leaving

**As a** member **I want to** delete my account **so that** my personal data is gone.

- The request ends all teams and roles at once and shows the date the account will be erased.
- The date is the end of the [grace period](../../../Humans.Gdpr/Docs/Gdpr.md#deletion-grace-period), or of the ticket hold when that is later.
- Until then the member can cancel. Teams and roles do not come back by themselves.
- A request made while another is pending is refused.

### Joining two accounts

**As a** member with two accounts **I want to** make them one **so that** everything about me is in one place.

- The member adds the other account's address, opens the emailed link in the same session and presses the button.
- If both accounts have names, they see both and choose which to keep. Otherwise the signed-in account is kept.
- The merge is refused when either account is rejected, suspended by an admin or waiting for deletion.

## State changes

| Change | From | To |
|---|---|---|
| Names filled in | Bare | Active |
| Deletion requested | Active, Bare | DeletePending; a suspended or rejected account keeps its state and only gets the dates |
| Deletion cancelled | DeletePending | Active, or Bare while names are missing |
| Consents missing | Active, Bare, DeletePending | Suspended |
| Suspended by an admin | Active, Bare, DeletePending, Suspended | AdminSuspended |
| Suspension lifted | Suspended, AdminSuspended | DeletePending if a deletion was requested, else Active or Bare |
| Signup rejected | Any but Rejected, Deleted, Merged | Rejected |
| Merged into another | Any but Deleted, Merged | Merged; a pending deletion is dropped |
| Erased | Any | Deleted |

Any other change is refused and leaves the account as it was. Clearing a name never takes access away.

## Deletion

Before erasing a due account, the nightly job checks for a ticket again: one taken after the request holds the account too. Each account merged into this one is erased first, this one last. Every section erases its own data and declares what it keeps and why.

If one account fails, the job goes on with the others, and the failed one is tried again the next night. The last email is not kept or retried, so no trace of the address remains.

The account row stays, empty and locked, under the name "Deleted User". The person's confirmed addresses go on the erased list as fingerprints.

## Unfinished signups

Somebody who signed up themselves and never got through the [guided flow](../../../Humans.Onboarding/Docs/Onboarding.md#the-guided-flow) is reminded, warned and then deleted. The days count from the last sign-in and are set on the Users tab of `/Settings`:

| Default | What happens |
|---|---|
| Day 7 | First reminder |
| Day 30 | Second reminder |
| Day 55 | Final warning, with the date the deletion will be requested |
| Day 60 | Deletion requested, with the usual grace period, ticket hold and cancel link |

- Nobody skips a step, and the gaps between steps always hold. An account that was already older than that when this began starts with the first reminder and is deleted no sooner than 53 days later, plus the grace period.
- Only an account that is Active or Bare takes part, and only when it has a recorded sign-in.
- A sign-in is counted when somebody signs in, not when they open a page with a session that is still valid.
- The links in the reminders open the guided flow on the step that is missing.

## What a merge keeps

- Every section moves its own rows to the survivor.
- What the kept profile already has wins. It takes over what it has blank: bio, pronouns, interests, medical conditions, birthday, place, emergency contact and picture.
- Place and emergency contact each move as a whole, never half.
- Notes to the Board and admin notes of both accounts are kept.
- An account without a legal name takes all names from the other one.
