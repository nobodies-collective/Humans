<!-- freshness:triggers
  src/Sections/Humans.Governance/Domain/**
  src/Sections/Humans.Governance/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Governance owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Governance data model

The rules are in [Governance.md](Governance.md). User ids are bare references to Users, with no foreign key. Enums are stored by name. "Per language" fields are jsonb, from language to text.

## Application

**Table:** `governance_applications`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | The applicant |
| MembershipTier | MembershipTier | Colaborador or Asociado |
| Status | ApplicationStatus | |
| Motivation | string(4000) | |
| AdditionalInfo | string(4000)? | |
| SignificantContribution | string? | Asociado only |
| RoleUnderstanding | string? | Asociado only |
| AsociadoCriteria | AsociadoCriteria? | Flags, the membership policy criteria ticked. Null for Colaborador and on old applications |
| Language | string(10)? | Interface language at submission |
| SubmittedAt, UpdatedAt | Instant | |
| ResolvedAt | Instant? | When approved, rejected or withdrawn |
| ReviewedByUserId | Guid? | |
| TermExpiresAt | LocalDate? | Set on approval; the last day of the term |
| BoardMeetingDate | LocalDate? | |
| DecisionNote | string(4000)? | The Board's collective note, shown to the applicant |
| RenewalReminderSentAt | Instant? | |

There is no history table: an application's history is built from this row.

## BoardVote

**Table:** `governance_board_votes`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| ApplicationId | Guid | FK → Application, cascade |
| BoardMemberUserId | Guid | Unique with `ApplicationId` |
| Vote | VoteChoice | |
| Note | string(4000)? | Not used |
| VotedAt, UpdatedAt | Instant, Instant? | |

## MembershipTierRecord

**Table:** `governance_membership_tiers`

| Property | Type | Notes |
|----------|------|-------|
| UserId | Guid | PK. Somebody without a row is a Volunteer |
| Tier | MembershipTier | A Volunteer row records a term that ended |
| GrantedAt | Instant | When this tier was written |
| ExpiresAt | LocalDate? | The end of the term |
| GrantedByApplicationId | Guid? | Null for Volunteer, and for an old tier with no matching application |

## GeneralAssembly

**Table:** `governance_general_assemblies`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| StartsAt | Instant | Shown in the organisation's time zone |
| Location | string(500) | A place or a meeting link |
| Intro | per language | Markdown |
| AnnouncedAt | Instant? | |
| CreatedAt, UpdatedAt | Instant | Who did it is in the audit log only |

## AssemblyVote

**Table:** `governance_assembly_votes`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Title | per language | |
| OfficialText | per language | Markdown. May be empty only on an agenda election |
| OfficialCulture | string(10) | The language that is binding; the others are translations |
| InfoUrl | string(2000)? | http or https only |
| Kind | AssemblyVoteKind | |
| RequiredMajority | RequiredMajority | |
| IndicativeAudience | IndicativeAudience | |
| Status | AssemblyVoteStatus | Indexed, also with `ClosesAt` |
| AssemblyDate | LocalDate? | For the acta; copied from the assembly's start |
| GeneralAssemblyId | Guid? | FK → GeneralAssembly, restrict. Null only on old votes |
| AgendaOrder | int? | Place on the agenda |
| Seats | int? | How many an election elects; null means one |
| ClosesAt | Instant | For an agenda item, seven days after the assembly starts |
| OpenedAt, OpenedByUserId | Instant?, Guid? | |
| ClosedAt, ClosedByUserId | Instant?, Guid? | No user means that it closed by itself |
| CancelReason | string(4000)? | |
| ResultJson | jsonb? | The result as counted at close |
| CreatedByUserId | Guid | |
| CreatedAt, UpdatedAt | Instant | |

## AssemblyVoteOption

**Table:** `governance_assembly_vote_options`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| VoteId | Guid | FK → AssemblyVote, cascade |
| Order | int | |
| Key | string(100) | What ballots record and the count uses. The same key in one assembly is the same person |
| Label | per language | The name on the ballot; the official record of who stood |
| UserId | Guid? | The candidate, if linked. For display only |
| Url | string(2000)? | The candidate's own page. For display only |

Only elections have options.

## AssemblyVoteRoster

**Table:** `governance_assembly_vote_roster_entries`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| VoteId | Guid | FK → AssemblyVote, cascade |
| UserId | Guid? | Null after erasure. Unique with `VoteId` where set |
| Tier | MembershipTier | When the vote opened |
| IsBoardMember | bool | When the vote opened |
| IsOfficial | bool | |
| NotifiedAt, ReminderSentAt | Instant? | So that no email repeats |

## AssemblyBallot

**Table:** `governance_assembly_ballots`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| VoteId | Guid | FK → AssemblyVote, cascade |
| RosterId | Guid | FK → AssemblyVoteRoster, cascade. Unique with `VoteId`. The ballot has no user id, so that erasure can unlink the voter |
| Choice | AssemblyBallotChoice? | Null once shredded |
| Ranking | jsonb list of keys? | Best first, for `Ranked` only. Null once shredded |
| Revision | int | 1 for the first ballot, one more per change |
| CastAt, UpdatedAt | Instant | |

## AssemblyBallotHistory

**Table:** `governance_assembly_ballot_history`

One row for every version of a ballot: `BallotId`, `Revision` (unique together), `Choice`, `Ranking` and when it was cast. FK → AssemblyBallot, cascade. Deleted when the vote closes.

## AssemblyVotePeek

**Table:** `governance_assembly_vote_peeks`

One row for every Peek: `VoteId` (FK → AssemblyVote, cascade), `AdminUserId` and `PeekedAt`.

## GovernanceBodyLinks

**Table:** `governance_body_links`

| Property | Type | Notes |
|----------|------|-------|
| Body | GovernanceBody | PK |
| GoogleGroupPrefix | string(64)? | The group address before the @ |
| UpdatedAt | Instant | |

## GovernanceBodyFile

**Table:** `governance_body_files`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Body | GovernanceBody | FK → GovernanceBodyLinks, cascade |
| GoogleId | string(256) | Unique with `Body` |
| ResourceType, Name, Url | | What Google has: a folder, a shared drive or a file |
| PermissionLevel | | What the body's members get |

## GovernanceBoardPosition

**Table:** `governance_board_positions`

| Property | Type | Notes |
|----------|------|-------|
| Position | BoardPosition | PK. An office nobody holds has no row |
| UserId | Guid | Unique |
| UpdatedAt | Instant | |

## Enums

- `MembershipTier`: Volunteer, Colaborador, Asociado
- `ApplicationStatus`: Submitted = 0, Approved = 2, Rejected = 3, Withdrawn = 4. The number 1 is not used
- `AsociadoCriteria`: OriginalElector = 1, EventLead = 2, VolunteerAndBurnContributor = 4, RepeatAttendeeAndBurnLead = 8, SustainedRole = 16
- `VoteChoice`: Yay, Maybe, No, Abstain
- `AssemblyVoteKind`: YesNo, RankedChoice
- `AssemblyVoteStatus`: Draft, Open, Closed, Cancelled
- `RequiredMajority`: Simple, TwoThirds
- `IndicativeAudience`: None, Colaboradores, AllMembers
- `AssemblyBallotChoice`: Yes, No, Abstain, Ranked
- `GovernanceBody`: Asociados, Colaboradores, Board
- `BoardPosition`: President, VicePresident, Secretary, Treasurer
