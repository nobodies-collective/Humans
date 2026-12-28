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

- **Workgroups-1.** Only people change a group's status; nothing does it by itself.
- **Workgroups-2.** Refusing, withdrawing or closing a group needs written reasons, which every member of the association can read in the register.
- **Workgroups-5.** An ended group stays readable.
- **Workgroups-10.** A sensitive group's roster, documents, meetings and history are for its members; its name, purpose and coordinators stay visible to all.
- **Workgroups-31.** A delivered document stays as it was when it was delivered.
- **Workgroups-20.** Entries the system writes in a group's history are never changed.
- **Workgroups-26.** Members can edit their group's Drive folder while the group is Active, and only read it once the group has ended.
- **Workgroups-15.** Any member may comment on a group's document while its comment period runs.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any active human | Read the register and the pages of groups that are not sensitive. Apply to form a group, ask to join one, withdraw the request, comment during a comment period |
| Member | Also read drafts and a sensitive group. While Active: edit the register entry, meetings, history and documents, run comment periods, answer or hide comments, choose the coordinators, end the group, leave |
| Coordinator | Everything a member can. Also let people in or turn them down, and make the group's surveys |
| Board, Admin | Everything a member can, on any group. Also take every register decision, register a group that already exists, appoint coordinators even after a group has ended, answer delivered documents, ask for a status update, and set the budget, the email address and the main Drive folder |

Board members can read every group's Drive folder through the main one. An ended group keeps its email group and members.

Members may see their group's surveys. The survey rights are in [Surveys](../../Humans.Surveys/Docs/Surveys.md).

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

- **After thirty days of silence** in an Active group, its coordinators get a reminder.
- **Ending or withdrawing a group** closes its Holded account to new bookings.
- **Erasing a person** keeps what they wrote in a group as the association's record (GDPR art. 17(3)(b)), without their name.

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
