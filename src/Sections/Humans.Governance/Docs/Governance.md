<!-- freshness:triggers
  src/Sections/Humans.Governance/**
-->
<!-- freshness:flag-on-change
  Application state machine, Board voting flow, term-expiry calculation, BoardVote deletion-on-finalize, and the assembly-vote lifecycle (roster snapshot at open, embargo + audited peek, ballot history deleted at close, shred, ranked-pairs counting chained along the agenda) — review when Governance service/entities/controllers change.
-->

# Governance

## Purpose

Governance is where the association decides things about itself on the record: who becomes a Colaborador or Asociado, for how long, and what the Asociados vote on. It also tells the rest of the app which tier a person holds.

**What good looks like.** Every decision has a recorded owner, date and reason. A member can see their own standing and history without asking anyone. A binding vote cannot be read early without leaving a trace, cannot change after it closes, and can be checked by hand from the published result.

**Deliberate choices.** Individual Board positions are destroyed at decision time; only the collective note survives. Electorates are frozen at open. Votes are never recounted.

**Out of scope.** Volunteer admission (Onboarding), consent records (Consent), team membership (Teams), proxy votes, quorum, PDF minutes.

## Invariants

- **Governance-3.** The voter list is frozen when voting opens.
- **Governance-6.** Asociados in term and Board members cast the official ballots, and only official ballots decide the result.
- **Governance-8.** An assembly vote is secret: other people only ever see totals.
- **Governance-10.** While a vote is open everyone can see how many people have voted, but not who is winning, because that would sway the people still to vote.
- **Governance-11.** Only an Admin can peek at the running totals, in an emergency, and each peek is recorded first.
- **Governance-14.** Ballots are shredded only after the 40-day period for challenging the assembly (LO 1/2002, Art. 40.3).
- **Governance-16.** A person casts or changes their own ballot, signed in, only while the vote is open.
- **Governance-17.** Once a vote opens, its question, options, rules and closing time cannot change.
- **Governance-19.** A closed vote is final: its result is the count stored at closing, never a recount.
- **Governance-23.** Abstentions never count: a question passes with more Yes than No (or two thirds of them, where set), a candidate with more for than against.
- **Governance-27.** Humans reports a tie in an assembly vote and never resolves it.
- **Governance-28.** One person gets at most one seat: elections are decided in agenda order.

[How an election is counted](features/assembly-votes.md#how-an-election-is-counted) has the full method.
- **Governance-33.** In the 24 hours before the assembly, everyone who was told voting is open and has not voted on every open item gets one email reminder.
- **Governance-34.** A person counts as Colaborador or Asociado only through an approved application, up to and including the last day of its term.
- **Governance-35.** A term ends on 31 December of the next odd year, or of the same year if approved before 1 October of an odd year.
- **Governance-39.** An application is decided only after a Board vote.
- **Governance-40.** When an application is decided or withdrawn, the individual Board votes and their notes are deleted; only the Board's collective note and the meeting date stay.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any member | See their own tier, term and applications, and who is in each body. Apply for Colaborador or Asociado, and withdraw a pending application. See every vote that has opened, its text and turnout, the results of closed votes, and announced agendas |
| Person on a voter list | Cast and change their ballot until the vote closes, and see it until the ballots are shredded |
| Board | See all applications and vote on them. Prepare assemblies, agendas and draft votes. Shred ballots once the wait is over. Edit each body's Google group and files |
| Admin | Everything the Board can, except vote on applications unless they are on the Board. Approve or reject applications. Announce an assembly. Open, stop and cancel votes, and Peek |
| Users Admin, Admin | Add and end Board seats, and set who holds each office |
| A body's own members | See that body's Google group and files |

The hourly job may close a vote whose time has passed and send the reminder. It takes no other action on a vote.

## Concepts

- **Body**: the Asociados, the Colaboradores or the Board, each with its own member list, Google group and files.
- **Application**: a request to become a Colaborador or Asociado, never a Volunteer.
- **Board vote**: one Board member's position on one application.
- **Assembly vote**: a binding vote of the association, on a question or an election. It is separate from a Board vote and from a survey.
- **Voter list** (roster): who may vote in one assembly vote, fixed when it opens.
- **Official** and **indicative** ballots: those that decide, and those that only show an opinion.
- **Embargo**: nobody learns how a vote is going while it is open.
- **Peek**: an Admin's look at the running totals in an emergency.
- **Shred**: erasing what each person chose, once the time to challenge has passed.
- **Acta**: the minutes of a General Assembly. The results page gives the Secretary the text with the numbers.
- **Office**: President, Vice President, Secretary or Treasurer. An office has at most one holder, and a person at most one office.

## Triggers

- **Erasing a person** keeps their ballots, tier record and application decisions, without the free text, because the law requires these records (LO 1/2002 art. 14; GDPR art. 17(3)).

## Architecture

**Owning services:** `ApplicationDecisionService` (applications and Board votes), `MembershipTierService` (tiers and terms), `AssemblyVoteService` (assemblies, votes, results), `GovernanceBodyLinksService` and `GovernanceBoardSeats` (bodies, seats, offices)
**Owned tables:** `governance_applications`, `governance_board_votes`, `governance_membership_tiers`, `governance_general_assemblies`, `governance_assembly_votes`, `governance_assembly_vote_options`, `governance_assembly_vote_roster_entries`, `governance_assembly_ballots`, `governance_assembly_ballot_history`, `governance_assembly_vote_peeks`, `governance_body_links`, `governance_body_files`, `governance_board_positions`
**Caching:** a member's tier, a Board member's count of unvoted applications, and the GitHub pull requests that agenda items link. `CachingAssemblyVoteService` holds the assembly lists, agendas, an assembly's results, and each member's vote list and outstanding ballots; every write clears them, the hourly sweep included, so a deadline that passes between two sweeps can show up to an hour late on those pages. One vote's own page, its results and the live tally are read fresh.

| Public interface | For |
|---|---|
| `IGovernanceService` | Reading a member's tier and who holds a tier in term. Tickets, Surveys and Agent read it |
| `MembershipTier` | The three tiers, stored by name |

What the code does on purpose, and a change could easily break:

- **Closing saves the Closed status before it reads the ballots**, and casting checks the vote again under the same lock. The other way round, a ballot the voter was told is recorded could be missing from the count.
- **Every change to a vote applies only if the vote is still in the state it was read in**, so that a late request cannot undo a step.
- **Only `GetResultsAsync` and `PeekAsync` may return totals.** A third way in changes the voting guarantees.
- **Results stored by the earlier instant-runoff count must still load.** In a chain of elections only their stored winner is left out.
- **A decision saves the application, the tier and the deleted Board votes in one go.** A failure leaves the application and its votes untouched.
- **A person with two merged accounts on a voter list gets one email.** One voted or already mailed place counts for both.
- **A reminder that failed is not marked as sent**, so the hourly job tries again without mailing anyone twice.
- **A file set to give no access is still reported to Google**, so that old access is removed. If the member list cannot be read, the body is left out of that run and nobody loses access.
- **Removing a file or changing a group address leaves the old sharing in Google as it is.**
- **Google stops syncing a group address that two things use.** Another body's address is refused; anything else in Humans that uses it is a warning.
- **Audit entries about a body carry the id of its former system team**, so its history stays in one place. Four old audit actions remain declared only so that old entries can be read: `TierTermExpiryCorrected`, `AssemblyVoteExtended`, `AssemblyVoteSeatsChanged` and `AssemblyBallotsViewed`.

## Reference

- [Data model](data-model.md): tables and fields
- [Routes](routing.md)
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- [Assembly votes](features/assembly-votes.md): drafting, ballots, counting and the legal basis
- [General Assembly agenda](features/general-assembly.md)
- [Tier applications](features/asociado-applications.md), [Board voting](features/board-voting.md) and [membership tiers](features/membership-tiers.md)
