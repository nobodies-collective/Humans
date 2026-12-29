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

- **Preapprovals-29.** A grant is a promise, not a payment: money moves only through an approved expense report.
- **Preapprovals-1.** A program never promises more than its ceiling.
- **Preapprovals-8.** A grant is used once, for one expense report.
- **Preapprovals-9.** A grant can be claimed up to the claim deadline.
- **Preapprovals-10.** An unused grant still counts toward the amount promised after the claim deadline.
- **Preapprovals-28.** Erasing a person keeps every decided grant, as an accounting record.
- **Preapprovals-15.** An application promises nothing until a manager approves it.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Member with a grant | See their own grants; file an expense against an open one |
| Any member, while a program accepts applications | Apply, and edit their pending application |
| Program manager | On their own programs: issue, approve, decline and revoke grants, and change an amount. Reviews the expense reports filed against them first |
| Board | See every program and its grants |
| FinanceAdmin, Admin | Everything a manager can, on every program. Additionally: create, edit and close programs, set the ceiling, name managers |

## Concepts

- **Program**: one pool of promises, with an account in Holded, a claim deadline, managers, and optionally a ceiling and applications. Not the event program.
- **Grant**: a promise to one person of up to one amount. An application is a grant that nobody has decided yet.
- **Fixed program**: everyone gets the same amount, as for travel. **Per-grant program**: each grant has its own, as for art projects.
- **Manager**: a person named on one program to decide its grants.
- **Claim deadline**: the last day to submit the expense report.
- **Claim**: submitting an expense report against a grant. **Consumed**: that report was approved.
- **Apply for a pre-approval**: what a member does here. "Application" alone means a Colaborador or Asociado application.

## Triggers

- **Before the claim deadline** people with an unused grant get a reminder email.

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
