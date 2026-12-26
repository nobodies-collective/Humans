<!-- freshness:triggers
  src/Sections/Humans.Workgroups/**
  tests/Humans.Workgroups.Tests/**
  src/Humans.Base/Users/IUserService.cs
  src/Sections/Humans.Auth/Contracts/ISystemRoleService.cs
  src/Sections/Humans.Finance.Contracts/IFinanceWrite.cs
  src/Sections/Humans.Holded/Contracts/IHoldedService.cs
  src/Sections/Humans.Google/Contracts/IGoogleSyncService.cs
  src/Sections/Humans.Google/Contracts/IGoogleDriveAccessSource.cs
  src/Sections/Humans.Google/Contracts/IGoogleGroupMembershipSource.cs
  src/Sections/Humans.Google/Contracts/IGoogleGroupSync.cs
  src/Sections/Humans.Calendar/Contracts/ICalendarFeedContributor.cs
  src/Sections/Humans.Surveys/Contracts/SurveysPermissions.cs
  src/Humans.Base/Permissions/IPermissionSource.cs
  src/Sections/Humans.Settings/Contracts/ISettingsService.cs
-->
<!-- freshness:flag-on-change
  Lifecycle transitions and the Dormant freeze, the one-or-two-coordinators rule, the
  document/comment-period rules, the daily rhythm job's actions, the budget rules
  (amount and Holded account ownership, clearing keeps the binding), and the GDPR
  erase-attribution-keep-content posture — review when Workgroups services, entities,
  or controllers change.
-->

# Workgroups

## Purpose

Workgroups is the register of the association's working groups, which a Board resolution obliges the Secretary to keep. A few members apply to work on one subject and promise to deliver something by a date. The Secretary registers the group, and it does its work here, in view of the members.

**What good looks like.** Every member can see which groups exist, what each promised and to whom, who to ask, and what came of it. A group keeps its meetings, history and documents in one place, asks the members for comments and answers them, and gets a reply from the Board on what it delivered.

**Deliberate choices.** It is a register and a record, not a workflow engine: registering a group recognises it and grants it no powers. People take every decision, and nothing registers or closes a group by itself. Groups are made for a time: a subject that comes back every year is a new group each year. Everybody in a group may do its work; coordinators only decide who joins.

**Out of scope.** Permanent teams (Teams), booking the money (Finance), running surveys (Surveys), binding votes (Governance).

## Invariants

"Member" here means a member of the group. The Secretary is a Board member, and everything the Secretary does, any Board member or Admin may do.

### The register

- **Workgroups-1.** Only the Board and Admins, never the system by itself, register, refer, refuse, withdraw, close or reactivate a group.
- **Workgroups-2.** Refusing, withdrawing or closing a group needs written reasons.
- **Workgroups-28.** Every member of the association can read in the register the reasons why a group was refused, withdrawn or closed.
- **Workgroups-3.** Members may end their own group only as delivered or abandoned, and not while one of its documents still takes comments.
- **Workgroups-4.** Members can do work in a group only while the group is Active.
- **Workgroups-29.** While a group is not Active, only decisions of the Board or an Admin change it.
- **Workgroups-5.** An ended group stays readable.
- **Workgroups-30.** Reactivating an ended group gives its members their work and files back.

### Members and coordinators

- **Workgroups-6.** Somebody who asks to join a group becomes a member only when a coordinator, the Board or an Admin lets them in.
- **Workgroups-7.** Whoever chooses the coordinators names one or two people, always members of the group.
- **Workgroups-8.** The last coordinator cannot leave without naming another member to take over.
- **Workgroups-9.** When a group ends or is withdrawn, its open requests to join are closed.

### Sensitive groups and drafts

- **Workgroups-10.** Only its members, the Board and Admins see a sensitive group's roster, documents, meetings and history.
- **Workgroups-11.** A sensitive group still shows its name, status, purpose, what it will deliver and its coordinators, so that people know whom to ask.
- **Workgroups-12.** A sensitive group's meetings never appear on the community calendar.
- **Workgroups-13.** Only members, the Board and Admins see a draft document.

### Documents and comments

- **Workgroups-14.** Comments are taken only on a published document, under one of its categories, and only while its comment period runs.
- **Workgroups-15.** Any active human may comment, in the group or not, except that a sensitive group takes comments from its members only.
- **Workgroups-16.** A document cannot be delivered while it still takes comments.
- **Workgroups-31.** A delivered document stays as it was when it was delivered.
- **Workgroups-17.** One answer to a whole category reaches only the comments still waiting; a comment already answered keeps its own answer.
- **Workgroups-18.** Hiding a comment needs a reason.
- **Workgroups-32.** Only the group's members, the Board and Admins see the text of a hidden comment, and others read "hidden by the group".
- **Workgroups-19.** The Board's answer to a document always comes with a note.
- **Workgroups-33.** The Board can answer only a delivered document.
- **Workgroups-34.** After the Board's answer "Deferred", a document still waits for a final answer.

### History

- **Workgroups-20.** Entries the system writes in a group's history are never changed.
- **Workgroups-35.** Any member of a group may edit or delete the entries that people wrote in its history.

### Budget, email group and files

- **Workgroups-21.** Only the Board and Admins see or set a group's budget, and the group's own coordinators do not see it either.
- **Workgroups-22.** A group's budget is a whole number of cents, zero or more.
- **Workgroups-36.** The budget of a refused or withdrawn group cannot be changed.
- **Workgroups-23.** If the group's Holded account cannot be made or found, neither the budget nor the registration is saved.
- **Workgroups-24.** Removing a group's budget keeps its Holded account linked.
- **Workgroups-37.** Linking a group to another Holded account changes nothing in the old account.
- **Workgroups-25.** Only the Board and Admins give a group its email address.
- **Workgroups-38.** Two groups cannot share one email address.
- **Workgroups-26.** Members can edit their group's Drive folder while the group is Active.
- **Workgroups-39.** Members can only read their group's Drive folder once the group has ended.
- **Workgroups-40.** A group that is neither Active nor ended gives nobody access to its Drive folder.
- **Workgroups-27.** No group is registered until it has its Drive folder.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any active human | Read the register and the pages of groups that are not sensitive. Apply to form a group, ask to join one, withdraw the request, comment during a comment period |
| Member | Also read drafts and a sensitive group. While Active: edit the register entry, meetings, history and documents, run comment periods, answer or hide comments, choose the coordinators, end the group, leave |
| Coordinator | Everything a member can. Also let people in or turn them down, and make the group's surveys |
| Board, Admin | Everything a member can, on any group. Also take every register decision, register a group that already exists, appoint coordinators even after a group has ended, answer delivered documents, ask for a status update, and set the budget, the email address and the main Drive folder |

Board members can read every group's Drive folder through the main one. An ended group keeps its email group and members.

Members may see their group's surveys. The survey rights are in [Surveys](../../Humans.Surveys/Docs/Surveys.md).

## Negative Access Rules

- Somebody who is not signed in, or whose account is not active, **cannot** open any workgroup page.
- Somebody outside the group **cannot** read its drafts, write in its history, or change its entry, meetings or documents.
- Somebody outside a sensitive group **cannot** comment on its documents, Board and Admins included.
- Somebody who asked to join **cannot** do the group's work, see a sensitive group, get into its files or be named coordinator.
- A plain member **cannot** let people in or turn them down.
- A coordinator **cannot** register, refer, refuse, withdraw, close or reactivate a group, answer a delivered document for the Board, or ask for a status update.
- Members of an ended group **cannot** change anything in it, not even answer a comment.
- The Board and Admins **cannot** let people into a group that is not Active.

## Concepts

- **Workgroup**: one entry in the register. It has its own members and is not a team.
- **Deliverable sentence**: "By [date] we will deliver [what] to [Board, Assembly or community]."
- **Applied**, **Referred**: waiting for registration. The Secretary refers an application when the whole Board should look at it.
- **Active**: registered and working.
- **Refused**, **Withdrawn**: not registered, or its registration taken back.
- **Dormant**: ended, because it delivered, was abandoned, or was closed after going quiet.
- **Sensitive**: a group whose content is for its members.
- **Document**: a text of the group, first **Draft**, then **Published**, then **Delivered**.
- **Comment period**: the time in which a published document takes comments.
- **Disposition**: the Board's answer to a delivered document (Accepted, Declined, Deferred or Noted), or the group's answer to a comment.
- **Meeting notes**: a history entry about one meeting. The meeting's description is written beforehand.

## Triggers

- **Applying to form a group** makes the applicant its first coordinator.
- **Applying to form a group** emails the Board.
- **Referring** an application emails the Board.
- **Registering, refusing, withdrawing, closing, ending or reactivating** a group notifies and emails its coordinators.
- **A request to join** shows up in the coordinators' to-do list; nobody gets a message about it.
- **Letting somebody in or turning them down** tells that person.
- **Changing a group's coordinators** notifies and emails everybody who became or stopped being one.
- **Delivering a document** emails the Board.
- **The Board's answer to a delivered document** notifies the group's members and emails its coordinators.
- **After thirty days of silence** in an Active group, its coordinators get a reminder, and another every thirty days.
- **An update, meeting notes or a meeting** counts as activity of the group, so its thirty days of silence start again.
- **A repeating meeting** counts as activity of the group only once, on its first date.
- **An application undecided after 14 days** is marked urgent for the Board, and that is recorded in the audit log.
- **A delivered document unanswered after 60 days** is marked overdue.
- **An Active group without a coordinator** appears in the Admin Problems panel until somebody appoints one or ends the group.
- **Ending or withdrawing a group** closes its Holded account to new bookings.
- **Reactivating a group** opens its Holded account to new bookings again.
- **When a group's Holded account cannot be closed or opened**, the group's status still changes.
- **Decisions by the Board, choices about members, hidden comments, and edited or deleted history and meetings** write an audit entry.
- **Merging two accounts** moves everything they have in Workgroups to the surviving account.
- **Merging two accounts** that are in the same group leaves one membership, as a coordinator if either was one.
- **Erasing a person** keeps what they wrote in a group, as the association's record (GDPR art. 17(3)(b)).
- **Erasing a person** deletes their group memberships.
- **Erasing a person** unlinks them from everything they wrote or did in a group.
- **A data export** contains the person's applications, memberships, history entries, meetings, documents and comments.

## Architecture

**Owning services:** `WorkgroupService`, behind the caching `CachingWorkgroupService`
**Owned tables:** `workgroups`, `workgroup_members`, `workgroup_meetings`, `workgroup_log_entries`, `workgroup_documents`, `workgroup_document_comments`, `workgroup_settings`
**Caching:** the whole register is held in memory as one entry and cleared on every write.
**Public interfaces:** none. Workgroups hands its meetings, Drive and email access, survey rights and problems to the sections that show or apply them.

What the code does on purpose, and a change could easily break:

- **Badges that depend on the date are worked out on each read.** Kept in the cache, they would go stale overnight.
- **Every group with a Drive folder is reported to Google, even with nobody in it.** Otherwise people would keep the access they had.
- **Google stops syncing an email group that two things claim.** Using an address that a team or camp already has is therefore a warning, and only another workgroup's address is refused.
- **Removing the email address leaves the Google group's members as they are.**
- **The Holded account is made before anything is saved**, so that a failure changes nothing here.
- **A group's web address follows its name.** Its id also works in every link, and no group can be called `apply` or `admin` there.
- **Meetings repeat daily at most**, because each series is expanded from its first date on every page view.
- **Three kinds of history entry are never written but must stay in the code:** `DormancyInquiry`, `SurveySubmitted` and `SurveySent`. They are stored by name, and old rows could not be read without them.

## Reference

- [Data model](data-model.md): tables and fields
- [Routes](routing.md)
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- [Workgroup budget](../../../../docs/features/global/workgroup-budget.md)
