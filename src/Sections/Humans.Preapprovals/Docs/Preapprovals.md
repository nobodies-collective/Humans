<!-- freshness:triggers
  src/Sections/Humans.Preapprovals/**
  tests/Humans.Preapprovals.Tests/**
-->
<!-- freshness:flag-on-change
  The grant state machine and who moves it, the ceiling check, the claim-deadline semantics
  (a date check at submit, nothing automated), who creates programs vs manages grants, the
  reminder job's send-and-record-only posture, and the GDPR keep-decided-delete-pending
  posture — review when Preapprovals' services, entities or controllers change.
-->

# Preapprovals

## Purpose

Preapprovals is the one place to promise a person money ahead of time: this person will get up to this much if they spend it on the agreed thing and file the expense by a set date. Creativity grants and travel reimbursements use it today.

**What good looks like.** A person knows how much they were promised, for what and until when, before they spend. The association never promises more than the pool holds. A promise is used once, for one expense report.

**Deliberate choices.** A promise is not a payment: nothing is paid until an expense report is approved. When the date passes, nothing is cancelled by itself; the grant just cannot be used until someone moves the date. Any future program that needs a "we'll cover this" promise uses this section too, instead of building its own.

**Out of scope.** Filing, checking and paying the expense (Expenses and Finance), and applying to become Colaborador or Asociado (Governance).

## Invariants

### Promises

- **Preapprovals-1.** The amounts of a program's open, claimed and used grants together never go above the program's ceiling.
- **Preapprovals-19.** Nobody can lower a program's ceiling below the total of its open, claimed and used grants.
- **Preapprovals-2.** Issuing to many people at once gives every one of them a grant, or none.
- **Preapprovals-3.** In a fixed program every grant is issued at the program's amount.
- **Preapprovals-20.** In a per-grant program the manager sets the amount of each grant.
- **Preapprovals-4.** A grant's amount changes only when a manager or finance admin changes it.
- **Preapprovals-21.** Every change of a grant's amount is recorded with the old and the new amount.
- **Preapprovals-5.** Amounts and ceilings are above zero with at most two decimals; anything else is refused, not rounded.
- **Preapprovals-6.** Whether a program is fixed or per-grant cannot change once it has a grant.

### Life of a grant

- **Preapprovals-7.** An application is either approved, which makes it an Open grant, or declined.
- **Preapprovals-22.** The status of an Open grant can change only to Claimed or Revoked.
- **Preapprovals-23.** The status of a Claimed grant can change only to Consumed, to Revoked, or back to Open when its expense report is withdrawn or drops the grant.
- **Preapprovals-24.** A grant that is Consumed, Declined or Revoked never changes status again.
- **Preapprovals-8.** A grant is held by one expense report at a time, and used up by one.
- **Preapprovals-9.** A grant can be claimed up to and including the claim deadline, in the association's time zone.
- **Preapprovals-18.** A report that was sent in before the claim deadline can be sent in again after it.
- **Preapprovals-10.** An unused grant stays Open after the claim deadline, so it still counts toward the amount promised.
- **Preapprovals-11.** No grant is issued or approved in a closed program or after its deadline.
- **Preapprovals-12.** Closing a program leaves the grants already given usable until the deadline.

### Applications

- **Preapprovals-13.** A person has at most one pending application per program.
- **Preapprovals-25.** Applying again to the same program edits the person's pending application.
- **Preapprovals-14.** A person can apply only while the program is open, accepts applications and its deadline has not passed.
- **Preapprovals-15.** An application is not a promise until a manager approves it.
- **Preapprovals-26.** In a per-grant program, the manager may approve another amount than the person asked for.

### People and records

- **Preapprovals-16.** A grant is issued only to a real, current account.
- **Preapprovals-27.** A grant issued to an account that was merged goes to the account that remains.
- **Preapprovals-17.** Erasing a person deletes their pending applications and their place as a program manager.
- **Preapprovals-28.** Erasing a person keeps every decided grant, because accounting records must be kept by law.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Member with a grant | See their own grants; file an expense against an open one |
| Any member, while a program accepts applications | Apply, and edit their pending application |
| Program manager | On their own programs: issue, approve, decline and revoke grants, and change an amount. Reviews the expense reports filed against them first |
| Board | See every program and its grants |
| FinanceAdmin, Admin | Everything a manager can, on every program. Additionally: create, edit and close programs, set the ceiling, name managers |

## Negative Access Rules

- A member **cannot** open the admin pages, or see another person's grant.
- A member with no grant, no managed program and nothing to apply to **cannot** open `/Preapprovals`.
- A program manager **cannot** create, edit or close a program, set its ceiling or name managers.
- A manager of one program **cannot** see or act on another program's grants.
- Board **cannot** change anything.
- An expense report **cannot** claim a grant that another report holds.
- An expense report **cannot** release or use a grant that it does not hold.
- The reminder job **cannot** change a grant or a program.

## Concepts

- **Program**: one pool of promises, with an account in Holded, a claim deadline, managers, and optionally a ceiling and applications. Not the event program.
- **Grant**: a promise to one person of up to one amount. An application is a grant that nobody has decided yet.
- **Fixed program**: everyone gets the same amount, as for travel. **Per-grant program**: each grant has its own, as for art projects.
- **Manager**: a person named on one program to decide its grants.
- **Claim deadline**: the last day to submit the expense report.
- **Claim**: submitting an expense report against a grant. **Consumed**: that report was approved.
- **Apply for a pre-approval**: what a member does here. "Application" alone means a Colaborador or Asociado application.

## Triggers

- Every program change, manager change, grant decision, claim and reminder writes an audit entry.
- **Issuing a grant or approving an application** sends the person a notification and an email.
- **Submitting an expense report against a grant** removes the person's notification about that grant.
- **Withdrawing an expense report** brings back the person's notification about the grant it claimed, if that grant can still be claimed.
- **Applying for a pre-approval** sends every manager of the program a notification and an email.
- **Deciding an application** removes the managers' notification about it.
- **Editing a pending application** sends the managers an email but no new notification.
- **Declining an application, revoking a grant or changing its amount** sends the person a notification and an email.
- **Revoking a claimed grant** also asks the person to correct the expense report.
- **Moving the claim deadline** emails everybody with an open grant, also if the old deadline had passed.
- **Moving the claim deadline** sends a new notification to everybody whose expired open grant can be claimed again.
- **Every night** people with an unused grant get a reminder email in the last 14 days and again in the last 3, once each per deadline.
- **A data export** holds the person's grants, and the programs and grants they created, managed or decided.
- **Merging two accounts** moves everything in Preapprovals to the account that remains.
- **Merging two accounts that both applied to the same program** keeps only the older pending application.

## Architecture

**Owning services:** `PreapprovalService` (programs, grants, applications), `PreapprovalDeadlineReminders` (nightly reminders), `PreapprovalNotices` (notifications and emails)
**Owned tables:** `preapproval_programs`, `preapproval_program_managers`, `preapproval_grants`, `preapproval_sent_reminders`
**Caching:** none; there are a few programs a year.

| Public interface | For |
|---|---|
| `IPreapprovalService` | Which grants exist and can be claimed (Expenses) |
| `IPreapprovalWrite` | Claim, release and consume a grant (Expenses), because each must succeed or fail together with the report's own change |

What the code does on purpose, and a change could easily break:

- **Expenses runs claim, release and consume inside its own transaction.** The notices and audit are handed back to run after it commits, so a rolled-back report tells nobody anything.
- **Those three trust the person Expenses names.** Every other change checks the caller's role here.
- **Applying goes through one lock**, so two quick clicks edit one application instead of making two.
- **A failed notice never undoes a decision.** It is logged and the others still go out.
- **A failed reminder is not marked as sent**, so the next night tries again.
- **A grant keeps its report after a withdrawal and its amount after a revoke**, so the gap can be explained later.
- **There is no menu entry for members.** They arrive through a notification, an email or a link from a manager.

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [Pre-approvals](../../../../docs/features/global/preapprovals.md)
