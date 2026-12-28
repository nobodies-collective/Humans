<!-- freshness:triggers
  src/Sections/Humans.Grants/**
  tests/Humans.Grants.Tests/**
  src/Sections/Humans.LowIncome/Controllers/LowIncomeAdminController.cs
  src/Sections/Humans.YoungAdult/Services/YoungAdultService.cs
-->
<!-- freshness:flag-on-change
  Who may issue and revoke, the one-live-grant-per-person rule, expiry, the source write contract, and the notice paths.
-->

# Grants

## Purpose

Grants is the one record of who is entitled to what, for which event. A grant entitles a person to a thing, such as a cheaper ticket, early entry for build or staying late for strike.

**What good looks like.** Any part of the system that decides someone qualifies, such as Low Income, records it here in one simple way. A person always knows what they hold and when it ends. The Board can see every grant and who gave it or took it away.

**Deliberate choices.** Whether a grant is active is worked out from its dates, never stored. A revoked grant stays on record. A program is filled either by its managers by hand or by one other section, never by both.

**Out of scope.** Delivering the thing itself: codes, prices and gate lists belong to the section that hands it over. So does deciding who qualifies, which belongs to the section that records the grant.

## Invariants

- **Grants-1.** A person holds at most one unrevoked grant per program.
- **Grants-7.** A program gets its grants either from its managers or from the one section it names, never from both.
- **Grants-4.** A revoked grant stays on record.
- **Grants-12.** The section that fills a program decides who qualifies; Grants only keeps the record.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Grant holder | See their own grants on their profile |
| Program manager | On the programs they manage: see the program and its grants, issue by hand, revoke, and send the notice again |
| Grants Admin, Admin | The same on every program. Create and edit programs, open and close them, and name their managers |
| Board | See every program and its grants |
| Users Admin, Board, Admin | See all grants of one person on that person's admin page |
| Low Income, Young Adult | Issue and revoke in the open program that names them |

On a program filled by another section, managers cannot issue but can still revoke a grant or send its notice again.

## Concepts

- **Grant program**: one kind of entitlement for one event, with a name, what it entitles the person to, an optional expiry date and its managers. The entitlement text is shown to the holder word for word; the description is not.
- **Grant**: one person's entitlement under one program. It is **Active**, **Expired** or **Revoked**.
- **Source program**: a program filled by another section instead of by its managers.

## Triggers

None.

## Architecture

**Owning services:** `GrantService`
**Owned tables:** `grant_programs`, `grant_program_managers`, `grants`
**Caching:** none; there are few programs, and they are read rarely.

| Public interface | For |
|---|---|
| `IGrantService` | Reading a person's active grants and the list of programs. Tickets prices with them, and Young Adult finds its program |
| `IGrantWrite` | Issuing and revoking for the section a program names. It has to write, because that section decides who qualifies |
| `GrantsPolicies` | Who may open the Grants admin pages |

What the code does on purpose, and a change could easily break:

- **The other section passes only its own key.** Grants finds the open program, which is why there can be only one.
- **Issuing twice from another section is safe.** The second call returns the first grant and sends nothing. By hand, a person who already holds one is skipped.
- **A merge revokes the duplicate before it moves the grants.** The database refuses two live grants for one person, even for a moment.
- **"Notified at" is the last attempt, not proof of delivery.** It is set even when the email fails.

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- [Grants](features/grants.md): what each person uses it for
