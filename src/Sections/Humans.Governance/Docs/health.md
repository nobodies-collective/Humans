<!-- freshness:triggers
  src/Sections/Humans.Governance/**
-->

# Governance: target shape

Written fresh each section-doctor run, before any scan: the layout the section's behavior implies,
not a description of today's. Run history is at the bottom.

## 1. What the section does

Three jobs, all about the association deciding things and who belongs to which of its bodies.

**Tier membership.** A volunteer asks to become a Colaborador or an Asociado and says why. Each
Board member records a position, and an Admin closes the request at a Board meeting. Approval
gives the tier for a fixed term. The person is told by email and in the app. Before the term runs
out they are reminded to apply again; afterwards they keep any other tier still in term, or are a
Volunteer again.

**General Assemblies.** The Board prepares a meeting: when, where, an introduction and an agenda
of questions and elections, in every supported language. An Admin announces it by email, then
opens the voting, which freezes who may vote and emails them. Members go through the agenda item
by item, may skip and come back, and may change an answer until voting stops. Everyone can see how
many have voted; nobody sees which way it is going, except an Admin in an emergency, and that look
is shown beside the result. When voting stops, each result is counted once and kept. An election
fills its seats from pairwise comparisons, and somebody already elected on the same agenda is
passed over. The results of a meeting are one page, with text for the minutes and a download.
Later, once nobody can challenge the meeting any more, the Board can destroy what each person
chose. Meetings also show in the calendar.

**The bodies.** The Asociados, the Colaboradores and the Board each have a page: who is in it, its
mailing group and its files. Membership of the group and access to the files follow the member
list. Board seats and the four offices are given and ended there.

## 2. The shapes

| # | Question shape | Answered for | Surface |
|---|---|---|---|
| S1 | *What have I applied for, and what happened?* | the applicant | `GetOwnApplicationsAsync`, `GetUserApplicationDetailAsync`; `/Governance/Applications` |
| S2 | *What tier does this person hold today?* | every section | `IGovernanceService`, the section's whole public surface |
| S3 | *What is still on the Board's plate?* | Board, Admin | `GetUnvotedApplicationCountAsync`, `GetPendingApplicationCountAsync`, `GetBoardVotingDashboardAsync` |
| S4 | *Move one application along* | applicant, Board, Admin | `SubmitAsync`, `WithdrawAsync`, `CastBoardVoteAsync`, `ApproveAsync`, `RejectAsync` |
| S5 | *Whose term is ending or has ended?* | two jobs | `GetExpiringApplicationsNeedingReminderAsync`, `MembershipTierService.ExpireAsync` |
| S6 | *Prepare a meeting and its agenda* | Board, Admin | `CreateAssemblyAsync`, `UpdateAssemblyAsync`, `DeleteAssemblyAsync`, `CreateDraftAsync`, `UpdateDraftAsync`, `DeleteDraftAsync`, `PreFillTranslationsAsync`, `PreFillAssemblyTranslationsAsync` |
| S7 | *Run the meeting* | Admin | `AnnounceAsync`, `OpenAgendaAsync`, `MailAgendaOpenedAsync`, `StopAgendaAsync`, `StopAsync`, `CancelAsync` |
| S8 | *What is on, and what is left for me?* | members | `GetUpcomingAgendasAsync`, `GetAgendaAsync`, `GetVotesForMemberAsync`, `AssemblyVoteSteps` |
| S9 | *Record what I choose* | people on the voter list | `CastBallotAsync` |
| S10 | *What was decided, and who looked early?* | members; the peek for Admin | `GetAssemblyResultsAsync`, `GetResultsAsync`, `PeekAsync`, `GetPastAssembliesAsync` |
| S11 | *Destroy the choices once nobody can challenge them* | Board, Admin | `GetBallotShredAsync`, `ShredBallotsAsync` |
| S12 | *Who is in a body, and what does it share?* | members, Google's sync | `GovernanceBodyRosters`, `GovernanceBodyLinksService`, `GovernanceBodyGoogleSource` |
| S13 | *Who sits on the Board, in which office?* | Users Admin, Admin | `GovernanceBoardSeats` |
| S14 | *Keep it moving while nobody is looking* | one job | `RunSweepAsync` |
| S15 | *Export, erase, merge* | Gdpr, Users | four `IUserDataContributor` and four `IUserMerge` implementations |

- **S6 to S11 meet S1 to S5 in one place:** building the voter list reads the approved tiers in term.
- **S12 reads the same rows as S5 and the voter list,** so a body page, a Google group and a voter
  list agree on who is an Asociado.
- **Only S2 is public.** No other section reads applications, votes or bodies.

## 3. Structure

- **Applications and tiers:** two tables' worth of one decision, so one repository saves the
  application, the tier and the destroyed Board votes together. One service decides applications;
  one reads and expires tiers. Term dates are a pure function.
- **Assemblies and votes:** one repository, one service, and pure functions beside it for the count
  (`AssemblyVoteCounting`), the acta text (`AssemblyVotePresentation`) and a member's way through
  the agenda (`AssemblyVoteSteps`). An agenda item is a vote; there is no second item entity.
- **Bodies:** one repository for links, files and offices; one service for links, one for seats;
  one place that says who is in a body.
- **Who the caller is:** one class (`GovernanceCaller`), asked by every service. Nobody passes in
  who is acting.
- **Presentation:** one controller per audience, view components for the dashboard and the badge.
- **Contracts:** a folder with the tier reads and the tier enum. No write interface.

## 4. Invariants

**Tiers**

- Only Colaborador and Asociado can be applied for (`Domain/Application.cs#ValidateTier`).
- Only a submitted application can be voted on, decided or withdrawn
  (`ApplicationDecisionService.LoadDecisionApplicationAsync`, `ApplicationDecisionService.CastBoardVoteAsync`,
  `ApplicationDecisionService.WithdrawAsync`).
- A person has at most one submitted application (`ApplicationDecisionService.SubmitAsync`).
- No decision without a Board vote (`ApplicationDecisionService.LoadDecisionApplicationAsync`).
- The decision, the tier it grants and the end of its Board votes are one save
  (`ApplicationRepository.FinalizeAsync`).
- A term ends on 31 December of an odd year (`TermExpiryCalculator.ComputeTermExpiry`).
- A lapsed term stops counting the next day, whether or not the job has run
  (`MembershipTierService.TiersInTermAsync`).

**Votes**

- A vote belongs to an assembly (`AssemblyVoteService.DraftProblem`).
- A draft is invisible to members, and an agenda is until it is announced
  (`AssemblyVoteService.GetVoteForMemberAsync`, `AssemblyVoteService.AgendaForAsync`).
- Text and options change only in draft (`AssemblyVoteRepository.ReplaceOptionsAsync`); the start
  time is fixed and no item is added once one has opened (`AssemblyVoteService.VotingOpenedAsync`).
- The voter list is written once, in the save that opens the vote
  (`AssemblyVoteRepository.OpenWithRosterAsync`), with one row per person, official if any source
  makes them official (`AssemblyVoteService.BuildRosterAsync`).
- Official and indicative ballots are never added together (`AssemblyVoteService.ComputeResultAsync`).
- A ballot counts only while the vote is open, checked again under the vote's lock
  (`AssemblyVoteRepository.UpsertBallotAsync`).
- The Closed status is saved before a ballot is read for the count (`AssemblyVoteService.CloseAsync`).
- Totals leave the service only as a stored result or an audited peek
  (`AssemblyVoteService.GetResultsAsync`, `AssemblyVoteService.PeekAsync`).
- A peek is recorded before its totals are handed back (`AssemblyVoteService.PeekAsync`).
- A ballot's audit entry names the vote, never the choice or the ballot (`AssemblyVoteService.CastBallotAsync`).
- Every write to a vote names the state it was read in and is refused in any other
  (`AssemblyVoteRepository.UpdateAsync`).
- A vote past its closing time is closed for every reader (`AssemblyVoteService.SettleOneAsync`).
- A tie is reported, never resolved (`AssemblyVoteCounting.Elect`, `AssemblyVoteCounting.CountYesNo`).
- One person takes at most one seat across an agenda (`AssemblyVoteCounting.ElectInChain`), so an
  election cannot open ahead of an earlier one (`AssemblyVoteService.ChainPlace`).
- Choices are destroyed no sooner than 41 days after the last item closed, and only once every
  closed item has its stored result (`AssemblyVoteService.ShredBallotsAsync`).
- Erasing a person unlinks their voter-list row and keeps the ballot
  (`AssemblyVoteRepository.AnonymizeRosterForUserAsync`).
- Merging accounts leaves voter lists and ballots as cast (`AssemblyVoteService.ReassignAsync`).

**Bodies**

- An office has one holder and a person one office (`GovernanceBodyRepository.SetBoardPositionAsync`).
- Two bodies never share a group address (`GovernanceBodyLinksService.SetGroupAsync`).

## 5. Seams

None.

## 6. Deliberately not done

- **No cache over one vote's page, its results or the live tally.** The lists and agendas around
  them are cached, as are tiers and the count of unvoted applications, because pages read them on
  every load.
- **No recount.** A result that could be recomputed could change after it was published.
- **No concurrency tokens.** A write names the state it read, under the row's lock.
- **No code or localized-text type shared with Surveys,** and none promoted to Base.
- **No votes outside an assembly, no extending a vote, no proxy votes, no quorum, no PDF.**
- **No splitting of the vote service into collaborators.** An earlier split was folded back; the
  lifecycle reads in one place.

## 7. Load-bearing weirdness

- `AssemblyVoteService` is long. The order of steps in opening, closing and mailing was reached
  defect by defect, and the comments there say which.
- A closed vote without a result is one whose close was interrupted: the next reader or the hourly
  job finishes it after a grace period (`AssemblyVoteService.FinishInterruptedCloseAsync`).
- `EffectiveRosterAsync` follows merged accounts on every read because merging leaves the voter
  list alone: it is evidence of who could vote.
- `ApplicationRepository.FinalizeAsync` loads the Board votes to remove them because the in-memory
  test provider cannot `ExecuteDelete`. For the same reason `BeginLockedWriteAsync` returns null
  outside PostgreSQL.
- The repositories are singletons over a context factory; each call opens its own context.
- Audit subject types are stored text, so they are constants and never `nameof`.
- The acta text is plain and never translated: it goes into a legal document, for the numbers.
- The section references Consent for the statutes shown on `/Governance`.
- Results stored by the old instant-runoff count still load, but show only their winner in a chain.

## Run history

| Run | Date | Headline | PR |
|---|---|---|---|
| 1 | 2026-09-02 | Term expiry shown wrong on both member pages; dead `/Governance/MyApplications` notification link; dead surface removed; doc and comment truth | peterdrier/Humans#1580 |
| 2 | 2026-09-18 | Assembly votes reached the member guide, the routing table and `authorization.md`; tier plural fixed in four cultures; dead members and resource keys cut | peterdrier/Humans#1739 |
| 3 | 2026-11-12 | Docs no longer put the tier on the profile or the vote logic in one class; contract records no other section reads became internal | peterdrier/Humans#2378 |
| 4 | 2026-12-28 | Decided applications no longer show vote and finalize forms; guide, help and comments match the app; dead code out | nobodies-collective/Humans#1686 |
