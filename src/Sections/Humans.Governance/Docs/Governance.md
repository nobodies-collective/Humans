<!-- freshness:triggers
  src/Sections/Humans.Governance/**
-->
<!-- freshness:flag-on-change
  Application state machine, Board voting flow, term-expiry calculation, BoardVote deletion-on-finalize, and the assembly-vote lifecycle (roster snapshot at open, embargo + audited peek, ballot history deleted at close, shred, ranked-pairs counting chained along the agenda) — review when Governance service/entities/controllers change.
-->

# Governance

## Purpose

Governance is where the association decides things about itself on the record: who becomes a Colaborador or Asociado, for how long, and what the Asociados vote on. It also answers, for the rest of the app, "is this person in good standing?"

**What good looks like.** Every decision has a recorded owner, date and reason. A member can see their own standing and history without asking anyone. A binding vote cannot be read early without leaving a trace, cannot change after it closes, and can be checked by hand from the published result.

**Deliberate choices.** Individual Board positions are destroyed at decision time; only the collective note survives. Electorates are frozen at open. Votes are never recounted. No caching where a cache could leak a tally.

**Out of scope.** Volunteer admission (Onboarding), consent records (Consent), team membership (Teams), proxy votes, quorum, PDF minutes.

## Invariants

### Scope

- **Governance-1.** Governance covers Colaborador and Asociado applications, the Board's votes on them, and the association's assembly votes. A feature is not Governance's just because the Board uses it.
- **Governance-2.** Becoming a Volunteer never waits on a tier application.

### Who votes in an assembly vote

- **Governance-3.** The voter list is frozen when voting opens.
- **Governance-45.** Someone whose term ends after voting opens can still vote.
- **Governance-46.** Someone approved after voting opens cannot join the list.
- **Governance-47.** Someone suspended after voting opens stays on the voter list.
- **Governance-49.** A suspended person on the voter list can vote only once their account is active again.
- **Governance-4.** Only active accounts can vote. Asociados in term and Board members vote officially. The vote settings say who can vote in the indicative count: nobody, Colaboradores in term, or those Colaboradores plus the Volunteers team.
- **Governance-5.** A person gets one place on a vote's list, official if anything makes them official.
- **Governance-6.** Only official ballots decide the result. Indicative ballots are counted and shown apart, and never enter the official count, the verdict or the acta.
- **Governance-7.** If two accounts on the same voter list are merged, the person votes with one ballot: the one already cast, if there is one. If both accounts had already voted, both ballots stand and the audit log says so.

### Ballot secrecy and the embargo

- **Governance-8.** An assembly vote is secret: other people only ever see totals.
- **Governance-48.** A person sees their own ballot only on the vote page, in the voting flow, in "Your votes" and in their own data export.
- **Governance-9.** The results pages and assembly cards show nobody's ballot, the viewer's included, so they are safe on a projector.
- **Governance-10.** While a vote is open, nothing gives out its counts, rankings or ballots: no page, export or API, for any role. The only exceptions are a voter's own ballot and an Admin's Peek. Turnout is public.
- **Governance-11.** A Peek shows totals only, and is recorded and audited before the Admin sees them. Once the vote closes, its results page lists who peeked and when.
- **Governance-12.** An audit entry about a ballot names the voter and the vote, never the choice or the ballot record. Audit entries outlive erasure, so either would link an erased person to their vote.
- **Governance-13.** When a vote closes, the earlier versions of every ballot are deleted; only the standing ballot is kept. A cancelled vote keeps its earlier versions until the shred.
- **Governance-14.** Board or Admin can shred ballots 41 days after the last agenda item closed or was cancelled. Humans never does this automatically. An open item or a closed item without a stored result blocks shredding. The 41 days allow the 40-day challenge period under LO 1/2002, Art. 40.3, plus one day.
- **Governance-15.** Shredding erases what each person chose on the assembly's closed and cancelled items. It keeps the fact that they voted, the turnout and the stored results.

### Casting and closing

- **Governance-16.** A ballot can be cast or changed only while the vote is open and before its closing time.
- **Governance-42.** Only the person on the voter list can cast or change their ballot, signed in to their own account.
- **Governance-43.** A person has one standing ballot in a vote.
- **Governance-44.** The record that somebody voted is never deleted.
- **Governance-17.** Once a vote opens, its wording, options, kind, number of seats, majority, audience and closing time cannot change.
- **Governance-18.** The vote closes at its deadline, even if the hourly job has not run. Record the deadline as the closing time. If an Admin closes it early, record when they did.
- **Governance-19.** Closed and Cancelled are final. A vote never reopens; to redo one, create a new vote.
- **Governance-20.** The ballots are counted once, at close, and the count is stored. Everything published comes from that stored count, never from a recount.
- **Governance-21.** A ballot the voter was told is recorded is always in the count.
- **Governance-22.** Cancelling a vote needs a reason and produces no result.

### What decides a vote

- **Governance-23.** A simple-majority question passes with more Yes than No, fails with fewer, and is a tie when they are equal, including when nobody voted either way.
- **Governance-24.** A two-thirds question passes when Yes reaches two thirds of Yes plus No, rounded up. If nobody voted Yes or No, it fails. Elections cannot use two thirds.
- **Governance-25.** An abstention counts neither for nor against, in a question or an election.
- **Governance-26.** A candidate needs more votes for than against to win a seat. If no eligible candidate remains, leave the seat vacant.
- **Governance-27.** The system reports a tie and never resolves it. A tied question prints the President's casting-vote rule (statutes Art. 10.2) for the Secretary to record; an election never does.
- **Governance-28.** Elections in one assembly are decided in agenda order: someone elected in an earlier item cannot take a seat in a later one.
- **Governance-29.** Later changes to an agenda cannot alter a published election result. No ranked item can be created, moved or opened ahead of a ranked item of the same assembly that has opened or closed.

[How an election is counted](features/assembly-votes.md#how-an-election-is-counted) has the full method.

### General Assemblies

- **Governance-30.** Every vote is an item on a General Assembly's agenda, and an assembly cannot be deleted while it has items.
- **Governance-31.** Members see a draft vote only as a read-only item on an announced agenda. Before the announcement, only Board and Admin see the agenda.
- **Governance-32.** Once any item of an assembly has opened, no item can be added to its agenda, its start time cannot change, and it cannot be announced again. Its place, meeting link and introduction stay editable.
- **Governance-33.** In the 24 hours before the assembly, everyone who still has to vote on an open item they were emailed about gets one reminder.

### Tier applications and terms

- **Governance-34.** A person counts as Colaborador or Asociado only through an approved application whose term is still running. The last day of the term counts.
- **Governance-35.** Terms end on 31 December of an odd year: the year of approval if it is odd, otherwise the next. An approval from 1 October of an odd year gets the following cycle's end, so a renewal is not born expired.
- **Governance-36.** An Asociado application must name at least one of the alternative criteria in the membership policy. The applicant ticks them; Board voters see them and cannot change them.
- **Governance-37.** An application is Submitted, then Approved, Rejected or Withdrawn, and that outcome is final.
- **Governance-38.** Each Board member has one vote per application, which they can change until it is decided.
- **Governance-39.** A decision needs at least one Board vote and the date of the Board meeting. A rejection also needs a note.
- **Governance-40.** When an application is approved, rejected or withdrawn, the individual Board votes on it are deleted. Only the Board's collective note and the meeting date survive.
- **Governance-41.** Approval gives the applicant the tier they applied for, except that approving a Colaborador application does not lower an Asociado whose term is still running.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any member | See their own tier, term and applications, and who is in each body. Apply for Colaborador or Asociado, and withdraw a pending application. See every vote that has opened, its text and turnout, the results of closed votes, and announced agendas |
| Person on a voter list | Cast and change their ballot until the vote closes, and see it until the ballots are shredded |
| Board | See all applications and vote on them. Prepare assemblies, agendas and draft votes. Shred ballots once the wait is over. Edit each body's Google group and files |
| Admin | Everything the Board can, except vote on applications unless they are on the Board. Approve or reject applications. Announce an assembly. Open, stop and cancel votes, change the seats of an open election, and Peek |
| Users Admin, Admin | Add and end Board seats, and set who holds each office |
| A body's own members | See that body's Google group and files |

The hourly job may close a vote whose time has passed and send the reminder. It takes no other action on a vote.

## Negative Access Rules

- A member **cannot** see another person's application, or vote on one unless they are on the Board.
- A member with an application waiting for a decision **cannot** submit another, for any tier.
- Nobody **can** see another person's ballot on any screen, before or after the vote closes, Board and Admins included.
- Somebody who is not on the voter list **cannot** cast a ballot.
- The Board **cannot** announce an assembly, open, stop, cancel or peek at a vote, or change its seats.
- The Board **cannot** approve or reject an application, or change Board seats and offices.
- An account that is not active **cannot** be given a Board seat, and somebody without a seat **cannot** hold an office.
- Somebody outside a body, who is neither Board nor Admin, **cannot** see its Google group or files.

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

### Applications, terms and seats

- **Submitting** an application adds it to the to-do count of every Board member who has not voted on it.
- **Approving** gives the tier, asks Google to add the person to the body's group and files, and emails and notifies them. **Rejecting** emails and notifies them. A failed message changes nothing about the decision.
- **In the last ninety days of a term**, the member gets one reminder, unless they have already applied again.
- **When a term ends** without a renewal, the member leaves the body at once and Google access follows on its next run. A daily job sets their tier to another one they still hold in term, otherwise to Volunteer.
- **Ending a Board seat** also ends the person's office.
- **Each of these** except the reminder writes an audit entry, as does every edit of a body's group or files. A submission does not.

### Assemblies and votes

- **Announcing** an assembly shows the agenda to members and emails the chosen audience. Announcing again emails only people who have not had that exact text.
- **Opening the agenda** opens the draft items in order and stops at the first that cannot open; the ones before it stay open. Each voter gets one email for the items opened together. Opening also announces the assembly if that had not been done.
- **Emailing only the Board** at opening is refused for an assembly that was not announced, because the other voters could not find the votes.
- **Each item that opens** also notifies its voters in the app, until they vote or it closes.
- **Cancelling** emails everyone on the voter list.
- **Every step** writes an audit entry: drafting, editing, announcing, opening, casting, changing, peeking, closing, cancelling and shredding.

### Personal data

- **A data export** contains the person's applications, tier, Board office, places on voter lists with their ballots, what they did as an officer (votes drafted, opened or closed, and Peeks), their candidacies, and their Board votes on applications still open, without the note or the applicant.
- **Erasing a person** takes them off the voter lists by name but keeps the ballot, because the vote is a legal record of the association (GDPR art. 17(3)(b) and (e)). A candidate's name also stays, without the link to the person or their page.
- **An erased person's applications** are withdrawn if still open. They lose all their free text and keep the tier, the criteria, the decision and its dates. Notes the person wrote on other people's applications, as a Board member or when recording the decision, are erased too. Their tier record stays whole: the law requires a register of members (LO 1/2002 art. 14). Their Board office is deleted.
- **Merging two accounts** moves the applications, tier, office and officer actions to the surviving account.
- **When both merged accounts have a tier**, a running term beats an ended one, then Asociado beats Colaborador, then the later end date counts.
- **Merging two accounts** leaves voter lists and ballots as they were.
- **Merging an account on a voter list** is noted in the audit log.
- **Votes cast as a Board member** on undecided applications stay with the merged-away account.

## Architecture

**Owning services:** `ApplicationDecisionService` (applications and Board votes), `MembershipTierService` (tiers and terms), `AssemblyVoteService` (assemblies, votes, results), `GovernanceBodyLinksService` and `GovernanceBoardSeats` (bodies, seats, offices)
**Owned tables:** `governance_applications`, `governance_board_votes`, `governance_membership_tiers`, `governance_general_assemblies`, `governance_assembly_votes`, `governance_assembly_vote_options`, `governance_assembly_vote_roster_entries`, `governance_assembly_ballots`, `governance_assembly_ballot_history`, `governance_assembly_vote_peeks`, `governance_body_links`, `governance_body_files`, `governance_board_positions`
**Caching:** a member's tier, a Board member's count of unvoted applications, and the GitHub pull requests that agenda items link. Assembly votes are never cached, because a cache could leak a tally.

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
- **Audit entries about a body carry the id of its former system team**, so its history stays in one place. Three old audit actions remain declared only so that old entries can be read: `TierTermExpiryCorrected`, `AssemblyVoteExtended` and `AssemblyBallotsViewed`.

## Reference

- [Data model](data-model.md): tables and fields
- [Routes](routing.md)
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- [Assembly votes](features/assembly-votes.md): drafting, ballots, counting and the legal basis
- [General Assembly agenda](features/general-assembly.md)
- [Tier applications](features/asociado-applications.md), [Board voting](features/board-voting.md) and [membership tiers](features/membership-tiers.md)
