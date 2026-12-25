<!-- freshness:triggers
  src/Sections/Humans.Governance/**
-->
<!-- freshness:flag-on-change
  Governance member, Board and administrator journeys described below.
-->

# Assembly Votes

Asociados vote on the association's binding motions and elections, with a separate indicative audience when configured. The [Governance invariants](../Governance.md#invariants) own the rules on the voter list, secrecy, the embargo, closing and what decides a vote; its [Triggers](../Governance.md#triggers) own the emails and audit entries. This spec holds the drafting, ballot and counting details. Surveys' ballots remain a separate feature.

## User Stories

### US-V1: Board prepares a vote

As a Board member, I draft the binding text, translations and voting settings. For an agenda election I select the office and candidates, reusing candidate identities across items, and review translated blanks before opening.

### US-V2: Admin opens voting

As an Admin, I open a prepared vote so the eligible electorate is fixed and receives the appropriate notice and ballot link.

### US-V3: Cast and change my ballot

As a roster member, I vote from my phone, review my recorded ballot and amend it before closing. In an election I order candidates I accept and leave others unranked; an assembly's items I vote one per screen from its "Vote now" button, and its vote pages send me there to vote.

### US-V4: Close the vote

As an Admin, I stop voting when the assembly is ready to decide. A vote that reaches its deadline closes automatically so late ballots cannot enter its result.

### US-V5: Follow participation

As a human, I see turnout and revision activity while voting is open, without seeing choices or the live tally.

### US-V6: Inspect an emergency tally transparently

As an Admin, I use the audited Peek when an emergency requires it. As a human reading the closed results, I can see who looked early and when.

### US-V7: Read the result and minutes summary

As a human, I read the results of a whole assembly on one page (totals only, nobody's ballot), official and indicative results separately, and inspect the counting explanation. As the Secretary, I copy the acta summary or download the tally CSV for the minutes, including unresolved ties or vacant seats.

### US-V8: Trace what happened

As a Board member, I inspect the audit trail for lifecycle changes and ballot events (who voted and when, never what), so the association can account for the decision. Who voted what is never on a screen: in an emergency it is looked up in the database.

## Drafting rules

- The form refuses a draft with a missing or unreadable setting. It never fills in a default, which could lower the majority or change the binding language.
- An election can be saved before its candidates are known. It cannot open without at least one.
- Every candidate needs a name in the official language, or voters would see a blank line on a binding ballot.
- Every candidate in an election has a key, and no two share one. Across one assembly's elections the same key means the same person. Opening is refused if one linked member stands under two keys, or one key is linked to two members. A key may be linked in one election and unlinked in another.
- An election opens only with an agenda position no other election of its assembly shares, and only after every earlier election of that assembly has been opened or cancelled.

## Filling in a ballot

- The form works without JavaScript. Changing the controls never submits a ballot.
- Leaving candidates unranked is allowed. Giving two the same rank is refused.
- An election with one candidate offers Yes, No and Abstain instead of a ranking.
- A refused ballot leaves the recorded one untouched, and the voter is told.
- Voting for an assembly steps through its open items in agenda order, starting at the first without a vote. After each vote it goes to the next item without one, then back to skipped items, then to "Your votes". Skipping follows the same order.
- "Your votes" shows an election ballot as names in order, never as Yes or No. A No to a single candidate reads "Voting against" and the name.

## How an election is counted

1. **For and against.** Ranking someone is a vote for them; leaving them off is a vote against them. For a single candidate, Yes and No mean the same two things. An abstention is neither.
2. **Pairs.** A ballot puts everyone it ranks above everyone it leaves out. Those left out are level with each other. For each pair of candidates, the count is how many ballots prefer each one. These counts, with the for and against counts, are what is stored at close.
3. **Who is left.** People elected in an earlier item are left out, then everyone without strictly more for than against. If no more people remain than seats, all of them are elected and any other seat is vacant.
4. **Each seat.** Sort the pair wins by margin, then by winning votes. Keep them in that order, skipping any that would contradict those already kept by closing a circle. Whoever nobody beats takes the seat. Remove them and repeat.
5. **Ties.** A seat needs a tie-break when more than one person is unbeaten, or when a win was skipped among equally strong ones. With up to 8 candidates left at step 3, the whole count is run under every possible tie-break order. Someone is elected only if every order elects them; the other seats are tied between those elected under some order. With more than 8, the seats from the first that needs a tie-break are tied among everyone left.

The results page, the acta, the CSV and Peek all use this one calculation, so they always agree. The results page and CSV show each step. For a tied seat they show the steps of one of the orders and say so.

### Elections that follow each other

- The elections of one assembly form a chain in agenda order. Cancelled ones are skipped.
- While an earlier election is not closed and counted, a later one shows its counts and names nobody.
- If an earlier election has a tied seat, the later result is shown once per way that tie could end: "If Ana takes the tied seat in Secretary: ...".
- Official and indicative ballots each have their own chain. If an earlier election has no indicative count, its official winners are left out of the later indicative one.

## The results and the acta

- Official and indicative counts are shown separately, with the binding text and any Peeks.
- The acta uses the official-language names, the closing time in the organisation's time zone and who closed the vote.
- A cancelled vote shows its reason on the vote page and has no results page.

## Legal basis

Sources: Ley Orgánica 1/2002 and the association's statutes (Spanish original at `nobodies-collective/legal/Estatutos/ESTATUTOS NOBODIES.md`, also published at `/Legal`). The internal regulations (Reglamento de Régimen Interno) that the statutes mention did not exist when this was reviewed.

| Question | What the rules say | What Humans does |
|---|---|---|
| Who may vote? | Asociados vote (statutes Art. 22); Colaboradores are not members and may not (Art. 24). The Board is elected from the membership (Art. 11). | Asociados and Board members vote officially. Everyone else is indicative only. |
| Is electronic voting allowed? | Yes, unless most of those attending expressly object, and if identity and vote validity are guaranteed (Art. 8.2). Advance votes count with session votes (Art. 10.7). | Voters are identified by their login. An Admin can stop a vote if the assembly objects. |
| What majority? | Simple, more for than against (Art. 10.2). Changing the statutes needs two thirds of those present, with at least half the Asociados attending (Art. 10.4). Dissolution and disposal of assets have their own threshold (Art. 10.5, Art. 33). Paying the Board also needs a qualified majority (LO 1/2002 Art. 12.d). | Each vote is set to simple or two thirds. Humans does not check attendance. |
| Ties? | The President of the Board, or whoever chairs, may cast a deciding vote between opposing options (Art. 10.2). This does not apply to Board elections (Art. 11.2). | Ties are reported. The Secretary records any casting vote in the acta. |
| Quorum? | Half the members plus one on first call, any number on second (Art. 9.1). It is about attendance, not ballots. | Shows turnout. The Secretary decides quorum, in the acta. |
| What must the minutes contain? | A summary of the discussion, the text adopted, the vote numbers and who attended (Art. 8.6). | Gives the numbers and the adopted text. |
| Secret or named? | Neither the law nor the statutes says. Publishing who voted what is not required, and a person's vote is personal data. | Secret, by the association's choice. |
| Proxy votes? | Allowed if both people tell the Board 24 hours before (Art. 10.3). | Not supported. The Secretary records them in the acta. |
| Notice? | 15 days, by email to all Asociados (Art. 8.4). | The voting-opened email is not the legal notice. |

Only an Admin can open a vote while assembly voting is new. The intention is to let the Board do it later.

## Related Features

[General Assembly agenda](general-assembly.md) covers meeting preparation and whole-agenda actions. [Board Voting](board-voting.md) covers tier-application decisions. [Surveys ranked-choice voting](../../../Humans.Surveys/Docs/features/ranked-choice-voting.md) covers survey ballots.
