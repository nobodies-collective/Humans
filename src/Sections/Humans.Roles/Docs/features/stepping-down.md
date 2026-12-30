<!-- freshness:triggers
  src/Sections/Humans.Roles/Services/RoleStepDownService.cs
  src/Sections/Humans.Roles/Services/RolesEmails.cs
  src/Sections/Humans.Roles/Views/Roles/StepDown.cshtml
  src/Sections/Humans.Roles/Views/Roles/LeavingNote.cshtml
-->
<!-- freshness:flag-on-change
  Who may step down and read a leaving note, when a role ends, who is emailed, and when the dashboard item goes.
-->

# Stepping down from a role

## Business context

People leave a role by stepping down, not by disappearing. What they know should reach whoever comes next, even when
that person turns up months later.

## Stories and acceptance

- As a holder, I step down from a team role on a day between today and two months from now, and stay on the team. I may suggest someone; they are not told. Until that day I keep the role and can change my mind.
- On my last day the role ends, with or without a note.
- My dashboard asks for the leaving note until I finish it or say there is nothing to pass on. Emails remind me after 7 and 14 days.
- When my note is finished and somebody else has the role, now or later, both of us are asked to have a chat. Either of us can say it happened. I can say I can't; they can say the note is enough.
- While nobody has the role, my finished note waits and my dashboard is quiet.
- As a coordinator, I get an email as soon as somebody steps down, and can close a leaving note when the person can't be reached.

| Role given up | Who gets the email |
|---|---|
| Ordinary role | The team's coordinators, else the nearest parent team's, else the Roles Admins |
| Coordinator role | The Roles Admins and the team's other coordinators |

Never the person stepping down, and nobody twice for one role. Leaving a team with several roles sends one email per role.

## Leaving another way

Leaving the team ends every role there at once and opens a leaving note for each. Being unassigned, being removed and
deleting an account open none: that may follow a conflict, and a reminder that won't go away would be wrong.

## Not yet

Camp roles. Working groups refuse to lose their last coordinator until a replacement is named, and camps may want the
same. Teams don't: only an Admin or Roles Admin appoints a team's coordinator, so the last one could not leave until
an admin acted.

## Related

- [Roles invariants](../Roles.md)
- [Roles authorization](../authorization.md)
