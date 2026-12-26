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

- **Governance-1.** Governance covers Colaborador and Asociado applications, the Board's votes on them, and the association's assembly votes.
- **Governance-50.** A feature does not belong to Governance just because the Board uses it.
- **Governance-2.** Becoming a Volunteer never waits on a tier application.

### Who votes in an assembly vote

- **Governance-3.** The voter list is frozen when voting opens.
- **Governance-45.** Someone whose term ends after voting opens can still vote.
- **Governance-46.** Someone approved after voting opens cannot join the list.
- **Governance-47.** Someone suspended after voting opens stays on the voter list.
- **Governance-49.** A suspended person on the voter list can vote only once their account is active again.
- **Governance-4.** Only active accounts can vote in an assembly vote.
- **Governance-51.** Asociados in term and Board members cast official ballots in an assembly vote.
- **Governance-52.** The settings of an assembly vote say who can vote in the indicative count: nobody, Colaboradores in term, or those Colaboradores plus the Volunteers team.
- **Governance-5.** A person has only one place on an assembly vote's voter list.
- **Governance-53.** Somebody who qualifies for both an official and an indicative ballot gets the official one.
- **Governance-6.** Only official ballots decide the result of an assembly vote.
- **Governance-54.** Indicative ballots are counted and shown apart, never in the official count, the verdict or the acta.
- **Governance-7.** If two accounts on the same voter list are merged, the person votes with one ballot, which is the one already cast if there is one.
- **Governance-55.** If two accounts had both voted in the same assembly vote before they were merged, both ballots stand.
- **Governance-56.** The audit log records that two merged accounts had both voted in the same assembly vote.

### Ballot secrecy and the embargo

- **Governance-8.** An assembly vote is secret: other people only ever see totals.
- **Governance-48.** A person sees their own ballot only on the vote page, in the voting flow, in "Your votes" and in their own data export.
- **Governance-9.** The results pages and assembly cards show nobody's ballot, the viewer's included, so they are safe on a projector.
- **Governance-10.** While a vote is open, no page, export or API gives any role its counts, rankings or ballots, except a voter's own ballot and an Admin's Peek.
- **Governance-57.** The turnout of an assembly vote is public, even while the vote is open.
- **Governance-11.** A Peek is recorded and audited before the Admin sees the totals.
- **Governance-58.** A Peek shows totals only.
- **Governance-59.** Once a vote closes, its results page lists who peeked and when.
- **Governance-12.** An audit entry about a ballot names the voter and the vote, never the choice or the ballot record, because the entry outlives erasure and either would link an erased person to their vote.
- **Governance-13.** When a vote closes, the earlier versions of every ballot are deleted and only the standing ballot is kept.
- **Governance-60.** A cancelled vote keeps the earlier versions of its ballots until the ballots are shredded.
- **Governance-14.** Ballots can be shredded from 41 days after the assembly's last item closed or was cancelled: the 40-day challenge period (LO 1/2002, Art. 40.3) plus one day.
- **Governance-61.** Ballots are shredded only by the Board or an Admin, never automatically.
- **Governance-62.** Ballots cannot be shredded while an item of the assembly is open, or closed without a stored result.
- **Governance-15.** Shredding the ballots of an assembly erases what each person chose on its closed and cancelled items.
- **Governance-63.** Shredding the ballots of an assembly keeps the fact that each person voted, the turnout and the stored results.

### Casting and closing

- **Governance-16.** A ballot can be cast or changed only while the vote is open and before its closing time.
- **Governance-42.** Only the person on the voter list can cast or change their ballot, signed in to their own account.
- **Governance-43.** A person has one standing ballot in a vote.
- **Governance-44.** The record that somebody voted is never deleted.
- **Governance-17.** Once a vote opens, its wording, options, kind, number of seats, majority, audience and closing time cannot change.
- **Governance-18.** A vote closes at its deadline, even if the hourly job has not run.
- **Governance-64.** The recorded closing time of a vote is its deadline, or the moment an Admin closed it early.
- **Governance-19.** Closed and Cancelled are final for an assembly vote, so redoing one takes a new vote.
- **Governance-20.** The ballots of an assembly vote are counted only once, when the vote closes.
- **Governance-65.** Everything published about a vote's result comes from the count stored when the vote closed, never from a recount.
- **Governance-21.** A ballot the voter was told is recorded is always in the count.
- **Governance-22.** Cancelling a vote needs a reason and produces no result.

### What decides a vote

- **Governance-23.** A simple-majority question passes with more Yes than No, fails with fewer, and is a tie when they are equal, including when nobody voted either way.
- **Governance-24.** A two-thirds question passes when the Yes votes reach two thirds of all Yes and No votes, rounded up.
- **Governance-66.** A two-thirds question fails if nobody voted Yes or No.
- **Governance-67.** An election cannot use the two-thirds majority.
- **Governance-25.** An abstention counts neither for nor against, in a question or an election.
- **Governance-26.** A candidate needs more votes for than against to win a seat.
- **Governance-68.** A seat stays vacant if no eligible candidate remains for it.
- **Governance-27.** Humans reports a tie in an assembly vote and never resolves it.
- **Governance-69.** The result of a tied question prints the President's casting-vote rule (statutes Art. 10.2) for the Secretary to record.
- **Governance-70.** The result of a tied election never prints the President's casting-vote rule.
- **Governance-28.** Elections in one assembly are decided in agenda order: someone elected in an earlier item cannot take a seat in a later one.
- **Governance-29.** Later changes to an agenda cannot alter a published election result.
- **Governance-71.** No ranked item can be created, moved or opened ahead of a ranked item of the same assembly that has opened or closed.

[How an election is counted](features/assembly-votes.md#how-an-election-is-counted) has the full method.

### General Assemblies

- **Governance-30.** Every assembly vote is an item on a General Assembly's agenda.
- **Governance-72.** A General Assembly cannot be deleted while its agenda has items.
- **Governance-31.** Members see a draft vote only as a read-only item on an announced agenda.
- **Governance-73.** Before an assembly is announced, only the Board and Admins see its agenda.
- **Governance-32.** Once any item of an assembly has opened, the assembly gets no new items, keeps its start time and cannot be announced again.
- **Governance-74.** The place, meeting link and introduction of an assembly can still be changed after an item has opened.
- **Governance-33.** In the 24 hours before the assembly, everyone who still has to vote on an open item they were emailed about gets one reminder.

### Tier applications and terms

- **Governance-34.** A person counts as Colaborador or Asociado only through an approved application, up to and including the last day of its term.
- **Governance-35.** A term ends on 31 December of the next odd year, or of the same year if approved before 1 October of an odd year, so that no renewal is almost expired at the start.
- **Governance-36.** An Asociado application must name at least one of the alternative criteria in the membership policy.
- **Governance-75.** Board voters see the criteria the applicant ticked on an Asociado application but cannot change them.
- **Governance-37.** An application is Submitted, then Approved, Rejected or Withdrawn, and that outcome is final.
- **Governance-38.** Each Board member has one vote per application, which they can change until it is decided.
- **Governance-39.** A decision on an application needs at least one Board vote and the date of the Board meeting.
- **Governance-76.** Rejecting an application also needs a note.
- **Governance-40.** When an application is approved, rejected or withdrawn, the individual Board votes on it are deleted, and only the Board's collective note and the meeting date stay.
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

- Somebody who is neither on the Board nor an Admin **cannot** see another person's application.
- Somebody who is not on the Board **cannot** vote on an application, not even an Admin.
- A member with an application waiting for a decision **cannot** submit another, for any tier.
- Nobody **can** see another person's ballot on any screen, before or after the vote closes, Board and Admins included.
- Somebody who is not on the voter list **cannot** cast a ballot.
- The Board **cannot** open, stop, cancel or peek at a vote.
- The Board **cannot** announce an assembly.
- The Board **cannot** approve or reject an application.
- The Board **cannot** change Board seats and offices.
- An account that is not active **cannot** be given a Board seat.
- Somebody without a Board seat **cannot** hold an office.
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
- **Approving or rejecting an application** emails and notifies the applicant.
- **Approving an application** asks Google to add the person to the group and files of the body they join.
- **A failed message about an application** changes nothing about the decision.
- **In the last ninety days of a term**, the member gets one reminder, unless they have already applied again.
- **When a term ends** without a renewal, the member leaves the body (the Asociados or the Colaboradores) at once.
- **When a term ends** without a renewal, the person's access to the body's Google group and files ends at the next Google run.
- **After a term ends** without a renewal, a daily job sets the person's tier to another one they still hold in term, otherwise to Volunteer.
- **Ending a Board seat** also ends the person's office.
- **Approving or rejecting an application, the end of a term or Board seat, and every edit of a body's group or files** write an audit entry.
- **Submitting an application and the reminder before a term ends** write no audit entry.

### Assemblies and votes

- **Announcing an assembly** emails the chosen audience.
- **Announcing an assembly** shows its agenda to members.
- **Announcing an assembly again** emails only people who have not had that exact text.
- **Opening the agenda** opens the draft items in order and stops at the first one that cannot be opened.
- **An agenda that stops opening halfway** leaves the items that were already opened open.
- **Opening the agenda** sends each voter one email for all the items opened together.
- **Opening the agenda** also announces the assembly if that had not been done.
- **Emailing only the Board** at opening is refused for an assembly that was not announced, because the other voters could not find the votes.
- **Each item that opens** also notifies its voters in the app, until they vote or it closes.
- **Cancelling a vote** emails everyone on its voter list.
- **Every step** writes an audit entry: drafting, editing, announcing, opening, casting, changing, peeking, closing, cancelling and shredding.

### Personal data

- **A data export** contains the person's applications, tier, Board office and candidacies, and their places on voter lists with their ballots.
- **A data export** contains what the person did as an officer: the votes they drafted, opened or closed, and their Peeks.
- **A data export** contains the person's Board votes on applications still open, without the note they wrote or the applicant.
- **Erasing a person** keeps their ballots, because a vote is a legal record of the association (GDPR art. 17(3)(b) and (e)).
- **Erasing a person** removes their name from the voter lists.
- **Erasing a candidate** keeps their name in the election, without the link to the person or their page.
- **Erasing a person** removes all free text from their applications but keeps the tier, the criteria, the decision and its dates.
- **Erasing a person** withdraws their applications that are still open.
- **Erasing a person** erases the notes that they wrote on other people's applications, as a Board member or as the one who recorded the decision.
- **Erasing a person** keeps their tier record whole, because the law requires a register of members (LO 1/2002 art. 14).
- **Erasing a person** deletes their Board office.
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
