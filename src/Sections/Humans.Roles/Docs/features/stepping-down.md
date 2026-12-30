<!-- freshness:triggers
  src/Sections/Humans.Roles/Services/RoleStepDownService.cs
  src/Sections/Humans.Roles/Services/RoleTextService.cs
  src/Sections/Humans.Roles/Services/RolesEmails.cs
  src/Sections/Humans.Roles/Views/Roles/StepDown.cshtml
  src/Sections/Humans.Roles/Views/Roles/EditText.cshtml
  src/Sections/Humans.Roles/Views/Roles/TextHistory.cshtml
  src/Sections/Humans.Teams/Views/Team/Leave.cshtml
-->
<!-- freshness:flag-on-change
  Who may read and change a run book, who may step down, when a role ends, and who is told.
-->

# Run books and stepping down

## Business context

What someone knows about their role should reach whoever comes next, even when that person turns up months later. So
it is written on the role while they have it, not in a note when they leave.

## Stories and acceptance

- As a holder, I write down how my role works. The next holder finds it on the role's page, private role or not.
- An empty run book starts from four questions. Saved unanswered, it stays empty.
- As a holder, I also keep the public description right. My coordinators get a notification with a link to the history.
- Every version of both texts is kept, with who saved it and when. Whoever may change the text can restore one.
- As a holder, I step down from a team role on a day between today and two months from now, and stay on the team. The form shows the run book, and saves it together with the last day.
- I may suggest someone. The name goes in the email and is not stored; they are not told.
- Through my last day I keep the role, can change the run book, and can choose **Keep the role**. The day after, my place is free. Choosing today frees it at once.
- Put in a role, I get an email with a link to its page. The others in the role get none.

| Role given up | Who gets the email |
|---|---|
| Ordinary role | The team's coordinators, else the nearest parent team's, else the Roles Admins |
| Coordinator role | The Roles Admins and the team's other coordinators |

Never the person stepping down, and nobody twice for one role. Leaving a team with several roles sends one email per role.

## Leaving another way

**Leave team** shows someone with roles there a page listing them, with links to each run book and to stepping down
later instead. **Leave now** always works and ends every role at once. Without a role, leaving asks for one confirmation.

Being unassigned, being removed and deleting an account tell nobody: that may follow a conflict.

## Not yet

Camp roles. Working groups refuse to lose their last coordinator until a replacement is named, and camps may want the
same. Teams don't: only an Admin or Roles Admin appoints a team's coordinator, so the last one could not leave until
an admin acted.

## Related

- [Roles invariants](../Roles.md)
- [Roles authorization](../authorization.md)
