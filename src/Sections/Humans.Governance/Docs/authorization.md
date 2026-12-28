<!-- freshness:triggers
  src/Sections/Humans.Governance/**
-->

# Governance — Authorization

| Controller | Scope | Roles | Source |
|---|---|---|---|
| `GovernanceController` | Class | `[Authorize]` (authenticated) | — |
| `GovernanceApplicationsController` | Class | `[Authorize]` (authenticated) | `[AllowBeforeActiveMembership]` — the applicant side stays reachable before Active; the admin actions below carry their own policies |
| `GovernanceApplicationsController.Admin` | Action | `Board, Admin` | `PolicyNames.BoardOrAdmin` |
| `GovernanceApplicationsController.AdminDetail` | Action | `Board, Admin` | `PolicyNames.BoardOrAdmin` |
| `GovernanceBoardVotingController` | Class | `Board, Admin` | `PolicyNames.BoardOrAdmin` |
| `GovernanceBoardVotingController.Vote` | Action | `Board` | `PolicyNames.BoardOnly` |
| `GovernanceBoardVotingController.Finalize` | Action | `Admin` | `PolicyNames.AdminOnly` (POST `/Governance/BoardVoting/Finalize`; action-level override on class-level `BoardOrAdmin` — finalizes a board vote round by recording the meeting date and triggering application decisions) |
| `GovernanceVotesController` | Class | `[Authorize]` (authenticated) | — (every logged-in member sees every vote; only roster membership gates casting, and that is enforced in `IAssemblyVoteService`, not by a policy) |
| `GovernanceVotesAdminController` | Class | `Board, Admin` | `PolicyNames.BoardOrAdmin` (drafting) |
| `GovernanceVotesAdminController.Stop` | Action | `Admin` | `PolicyNames.AdminOnly` |
| `GovernanceVotesAdminController.Cancel` | Action | `Admin` | `PolicyNames.AdminOnly` |
| `GovernanceVotesAdminController.Peek` | Action | `Admin` | `PolicyNames.AdminOnly` (reads the embargoed tally; every look at an open vote writes an audit entry and a peek row published on the results page) |
| `GovernanceController.Assembly` | Action | authenticated (class) | — (the service answers null, so 404, to anyone but Board and Admin until the assembly is announced) |
| `GovernanceController.SetGroup` / `.AddFile` / `.RemoveFile` | Action | `Board, Admin` | checked in `GovernanceBodyLinksService` |
| `GovernanceController.AddBoardMember` / `.EndBoardMember` / `.SetBoardPosition` | Action | `UsersAdmin, Admin` | checked in `GovernanceBoardSeats` |
| `GovernanceAssemblyAdminController` | Class | `Board, Admin` | `PolicyNames.BoardOrAdmin` (assembly list, create, edit, delete, shred ballots) |
| `GovernanceAssemblyAdminController.Announce` | Action | `Admin` | `PolicyNames.AdminOnly` (it emails the association; after it, Board edits to the agenda are visible to members at once, by design, and audited) |
| `GovernanceAssemblyAdminController.AnnouncePreview` | Action | `Admin` | `PolicyNames.AdminOnly` |
| `GovernanceAssemblyAdminController.AnnounceToMe` | Action | `Admin` | `PolicyNames.AdminOnly` |
| `GovernanceAssemblyAdminController.VotingOpenedPreview` / `.VotingOpenedToMe` | Action | `Admin` | `PolicyNames.AdminOnly` (the voting-opened mail: preview, and a send to the caller only) |
| `GovernanceAssemblyAdminController.OpenVoting` | Action | `Admin` | `PolicyNames.AdminOnly` |
| `GovernanceAssemblyAdminController.MailVotingOpened` | Action | `Admin` | `PolicyNames.AdminOnly` (tells the electorate voting is open, after an opening that mailed the Board only) |
| `GovernanceAssemblyAdminController.ChangeSeats` | Action | `Admin` | `PolicyNames.AdminOnly` (changes a vote's seat count) |
| `GovernanceAssemblyAdminController.StopVoting` | Action | `Admin` | `PolicyNames.AdminOnly` |

Services check the caller themselves, through `GovernanceCaller`.
