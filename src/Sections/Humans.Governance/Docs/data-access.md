# Governance — Data Access

## Governance

Project: `src/Sections/Humans.Governance`; services under `Services/`,
repositories under `Data/`. **DbContext:**
`GovernanceDbContext`. Owns
`Applications`, `MembershipTiers` (`governance_membership_tiers`), `BoardVotes`,
`AssemblyVotes`, `AssemblyVoteOptions`, `AssemblyVoteRosterEntries`,
`AssemblyBallots`, `AssemblyBallotHistories`, `AssemblyVotePeeks`, `GeneralAssemblies` (`governance_general_assemblies`), `GovernanceBodyLinks` (`governance_body_links`),
`GovernanceBodyFiles` (`governance_body_files`), `GovernanceBoardPositions` (`governance_board_positions`).

`ApplicationRepository`, `AssemblyVoteRepository` and `GovernanceBodyRepository` are registered **Singleton** in `Section.cs`; they hold no state
and take an `IDbContextFactory`. The services below are Scoped.

`IGovernanceManagement` (internal) carries application reads, admin counts and renewal reminders
on `ApplicationDecisionService`. `MembershipTierService` implements the public
`IGovernanceService`. Both are keyed inner services behind Singleton caching decorators. [Governance.md](Governance.md#architecture)
names the readers outside this section. Nothing outside the section
writes Governance data: the section's own `MembershipTierExpiryJob` calls
the existing `MembershipTierService.ExpireAsync` directly; `MembershipTierService` records each `TierDowngraded` audit after its tier mutation commits.

Cross-section reads inside the section go through the read surfaces
(`IUserService`, `ITeamService`, `ILegalDocumentService`).

### ApplicationDecisionService (Scoped)

Repository: `IApplicationRepository`.

| Table | R/W |
|-------|-----|
| Applications | R/W |
| BoardVotes | R/W (removed for GDPR after decision) |

Cached by `CachingGovernanceManagement` (Singleton `TrackedCache<Guid, int>`, `Governance.UnvotedApplicationCounts`):
each Board member's unvoted count, loaded on first read. This service clears it after submit, withdraw,
approve, reject and merge, and evicts the voter's entry after a Board vote.

Cross-section calls via `IUserService`,
`ISystemRoleService`, `IEmailService`, `INotificationEmitter`, `INotificationAutoResolve`,
`IAuditLogService`, the section's `GovernanceBodySync`,
and the section's own `GovernanceEmails` builder. Implements `IGovernanceManagement`, `IUserDataContributor`, `IUserMerge`.
`EraseForUserAsync` withdraws an open application, then calls `IApplicationRepository.ScrubFreeTextForUserAsync`,
which clears the applicant's own free text (motivation, additional info,
contribution, role understanding) and reviewer prose on `Applications`, plus notes on `BoardVotes` the user cast as a
Board member — the tier/status/date skeleton stays (Ley Orgánica 1/2002
Art. 14, GDPR Art. 17(3)(b)).

Tier reads, the grant on approval and expiry downgrades
delegate to `MembershipTierService`.

### MembershipTierService (Scoped, internal)

Repositories: `IMembershipTierRepository`, plus `IApplicationRepository` (read-only — grant
and term data for expiry). Both interfaces resolve to `ApplicationRepository`, so approvals can commit the tier and application together.

| Table | R/W |
|-------|-----|
| MembershipTiers | R/W |
| Applications | R |

Cached by `CachingGovernanceService` (Singleton `TrackedCache<Guid, MembershipTier>`, `Governance.MembershipTiers`),
which wraps `IGovernanceService`: each looked-up member's tier, loaded on first read. This service clears it after
an expiry downgrade or a merge; `ApplicationDecisionService` clears it when an approval grants a tier. It also empties at each new UTC day.

Cross-section reads: `IUserService` resolves the merge chain for single-user reads and export.
Implements `IUserDataContributor` (slice `MembershipTier`; erasure retains the row — register
of members, Ley Orgánica 1/2002 Art. 14, GDPR Art. 17(3)(b)) and `IUserMerge` (survivor's tier
wins).

### CachingGovernanceService (Singleton, decorator of `IGovernanceService`)

No repository. `TrackedCache<Guid, MembershipTier>` (`Governance.MembershipTiers`, not warmed on
startup) over the keyed inner `MembershipTierService` (`"governance-inner"`), resolved in a fresh
scope per call. Only `GetMembershipTierAsync` is cached; every other read passes through. Cleared by
`MembershipTierService` and `ApplicationDecisionService`. Registered as `ICacheStats`.

### CachingGovernanceManagement (Singleton, decorator of `IGovernanceManagement`)

No repository. `TrackedCache<Guid, int>` (`Governance.UnvotedApplicationCounts`, not warmed on
startup) over the keyed inner `ApplicationDecisionService` (`"governance-management-inner"`),
resolved in a fresh scope per call. Only `GetUnvotedApplicationCountAsync` is cached; reads and
`MarkRenewalReminderSentAsync` pass through. Cleared or evicted by `ApplicationDecisionService`.
Registered as `ICacheStats`.

### GovernanceBodyLinksService (Scoped, internal)

Repository: `IGovernanceBodyRepository` (`GovernanceBodyRepository`).

| Table | R/W |
|-------|-----|
| GovernanceBodyLinks | R/W |
| GovernanceBodyFiles | R/W |

Each body's (Asociados, Colaboradores, Board) Google group prefix and Google files, and their edits from the
Manage card (audited, then `GovernanceBodySync`). Cross-section read: for adding a file,
`ITeamResourceService.LookUpDriveLinkAsync`; for a group address, `IGoogleGroupSync.IsClaimedAsync`. The retired `governance.body-links-from-teams` copy is a handover
(`Data/GovernanceBodyLinksHandover.cs`): its statements read `teams` (the old system team's `GoogleGroupPrefix`) and
`google_resources` (its active non-Group resources) directly, which only a handover may do. Writes `IAuditLogService`. No personal data.

### GovernanceBodyRosters (Scoped, internal)

Each body's members before account filtering: `IApplicationRepository.GetActiveApprovedTierUserIdsAsync`
(Asociados, Colaboradores) and `ISystemRoleService.GetActiveUserIdsInRoleAsync(Board)`. Reads no
Governance service, so Google's sync can reach it without a cycle. Used by `GovernanceIndexService` (which
filters through `IUserService`) and `GovernanceBodyGoogleSource`.

### GovernanceBodyGoogleSource (Scoped, internal)

`IGoogleGroupMembershipSource` and `IGoogleDriveAccessSource` for the bodies: reads `IGovernanceBodyRepository`
(R) and `GovernanceBodyRosters`. User ids only, no `IUserService`.

### GovernanceBodySync (Scoped, internal)

Reads `IGovernanceBodyRepository` (R) and asks `IGoogleGroupSync.RequestSyncAsync` /
`IGoogleSyncWrite.RequestSyncAsync` to sync one body's group and files. Called by `ApplicationDecisionService`
on approval, by `GovernanceBoardSeats` after a seat is added or ended, and by `GovernanceBodyLinksService` after an edit.

### GovernanceBoardSeats (Scoped, internal)

Adds and ends Board seats through `ISystemRoleWrite.AssignRoleAsync` / `RevokeRoleAsync`, finding the
seat with `ISystemRoleService.GetByUserIdAsync`; Auth stores and audits them. Owns the Board offices in
`governance_board_positions` through `IGovernanceBodyRepository` (R/W), and is that table's GDPR contributor and merge step.

### CachingAssemblyVoteService (Singleton, decorator of `IAssemblyVoteService`)

No repository. Five `TrackedCache`s, none warmed on startup, all on `/Debug/CacheStats`:
`Governance.AssemblyLists` (upcoming agendas and past assemblies), `Governance.AssemblyAgendas` and
`Governance.AssemblyResults` (per assembly), each keyed by whether the viewer is Board or Admin and by
language; `Governance.MemberVotes` (per member and language) and `Governance.OutstandingVotes` (per
member). Every write it passes on clears all five, the hourly sweep included; `AssemblyVoteService`
clears them when a vote closes and after an erasure or a merge. Every other read passes through.

### AssemblyVoteService (Scoped, keyed `"assembly-votes-inner"` — inner of `CachingAssemblyVoteService`)

Repositories: `IAssemblyVoteRepository`, plus the section's `IApplicationRepository`
(read-only — active approved Asociado/Colaborador tier user ids for the electorate).

| Table | R/W |
|-------|-----|
| Applications | R (via `IApplicationRepository.GetActiveApprovedTierUserIdsAsync`) |
| AssemblyVotes | R/W |
| AssemblyVoteOptions | R/W (draft only — content is immutable once Open) |
| AssemblyVoteRosterEntries | R/W (written once at open; afterwards only the `NotifiedAt` / `ReminderSentAt` stamps and the erasure tombstone) |
| AssemblyBallots | R/W (a shred empties `Choice` and `Ranking`; rows are never deleted) |
| AssemblyBallotHistories | R/W (never updated; deleted when the vote closes and by a shred) |
| AssemblyVotePeeks | R/W (insert only) |
| GeneralAssemblies | R/W (`GetAssembliesAsync`, `AddAssemblyAsync`, `UpdateAssemblyAsync` — which also moves its Draft votes' `AssemblyDate` in the same save — and `DeleteAssemblyAsync`, refused while any vote points at it) |

Cross-section calls via `IUserService`,
`ISystemRoleService`, `ITeamService`, `IEmailService`,
the section's own `GovernanceEmails` builder, `INotificationEmitter`,
`INotificationAutoResolve`, `IAuditLogService`, `IGoogleTranslationService`,
`IClock`. Implements
`IAssemblyVoteService`, `IUserDataContributor`, `IUserMerge`. Nothing on
`Humans.Governance.Contracts`: no other section reads votes.

`EraseForUserAsync` nulls the member's `AssemblyVoteRosterEntries.UserId`
and retains the linked ballot and history rows unlinked — the vote is a
legal record of the association (GDPR Art. 17(3)(b) / (e)), and the
tombstone keeps the turnout counts and the stored `ResultJson` valid. It also
nulls `AssemblyVoteOptions.UserId` and `Url` on every candidate linked to the member
(`UnlinkCandidaciesAsync`); the label stays. The candidacies export slice reads
the in-memory `GetAllAsync` set rather than a query of its own.
`ReassignAsync` (`ReassignVoteActorsToUserAsync`) moves only the vote actor
columns; roster rows and ballots stay on the merged-away id, audited per
vote, because they are the record of the vote rather than account state.
Member-facing reads resolve the chain instead — `EffectiveRosterAsync` for
the roster row, the resolved record's `UserInfo.AllUserIds` looped in
`ContributeForUserAsync`, and `RecipientsAsync` resolving every roster row's
user id through `GetUserInfosAsync` and grouping by the resolved human, so
mail reaches the survivor of a merge and one human gets one email however
many roster rows they hold.

**The embargo is a data-access property, not a UI one.** Only
`GetResultsAsync` (stored result, Closed only) and `PeekAsync` (AdminOnly,
audited, its peek row saved before it counts) return anything derived
from ballot content, and both return totals only. `IAssemblyVoteRepository.GetParticipationAsync`
aggregates roster and ballot rows without reading `Choice` or `Ranking`,
which is what makes the live stats safe to show to everyone.

### AssemblyVoteCounting (static)

Not a service and not in the `IApplicationService` inventory: a pure
static counting function over ballot values with no clock, no repository
and no DI. `AssemblyVoteService` counts once per close and stores the counts;
who is elected is worked out from them on each read.

### GovernanceMetricsService (Hosted, `PolledGaugeService`)

No repository, no cache, not part of the `IApplicationService` inventory
(a `System.Diagnostics.Metrics` gauge publisher, not a section service).
Polls `IGovernanceManagement` and `IGovernanceService` on a timer to publish
`humans.asociados` and `humans.applications_pending`, and owns the
`humans.applications_processed_total` counter `ApplicationDecisionService`
increments. The consent gauges are Consent's (`ConsentMetricsService`).

### GovernanceIndexService (Scoped)

No repository. Read-only assembly of the governance index view over
`IGovernanceManagement`, `ILegalDocumentService`, `ISystemRoleService`, `IUserService`,
`GovernanceBodyLinksService` and `GovernanceBodyRosters`.
No DB access, no cache.

### GeneralAssemblyCalendarContributor (Scoped)

No repository, no DB access, no cache. Calendar's `ICalendarFeedContributor`
fan-out: reads `IAssemblyVoteService.GetAssembliesAsync` and returns the
announced assemblies as `CalendarFeedItem`s to anyone in a `GovernanceBodyRosters` body. Read-only.

### GitHubPullRequestSource (Singleton, internal)

No repository, no DB access. Reads GitHub pull requests linked from agenda
items through Octokit (`PullRequest.Get`, `PullRequest.Files`), with the
`GitHubSettings` token. Its own `TrackedCache` (`Governance.GitHubPullRequests`,
on `/Debug/CacheStats`) keeps each read 10 minutes and a failure 1 minute.
Called only by `PullRequestPreviewViewComponent`.

### GovernanceEmails (Scoped, internal)

No repository. Pure builder — reads `GovernanceResource` (via
`IStringLocalizer<GovernanceResource>`) and `EmailSettings`, writes
nothing. Returns `EmailMessage` values for `ApplicationDecisionService`
and `AssemblyVoteService` to pass to `IEmailService.SendAsync`. No DB
access, no cache.

### GovernanceEmailPreviews (Scoped)

No repository. Read-only gallery contributor (`IEmailPreviewContributor`) — builds one sample per template via `GovernanceEmails`
for `/Email/EmailPreview`. No DB access, no cache.

---

### AssemblyVote static helpers

- `AssemblyVotePresentation`: static; builds the acta text. No data access.
