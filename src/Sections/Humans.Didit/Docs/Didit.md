<!-- freshness:triggers
  src/Sections/Humans.Didit/**
  tests/Humans.Didit.Tests/**
-->
<!-- freshness:flag-on-change
  The Didit API version and fields read, what is never stored or logged, and when the fake replaces the real client.
-->

# Didit

## Purpose

Didit connects Humans to [Didit](https://didit.me), an outside company that checks somebody's identity from a photo of their document and a selfie. Humans starts a check, sends the member to Didit's page, and reads the answer.

**What good looks like.** A member proves their age in a few minutes, on their phone, in their own language. Humans learns only what it needs, and nothing from their document stays behind here.

**Deliberate choices.** Humans never sees the document itself. Didit compares the name on it with the member's legal name, and we only learn whether they match. The answer always comes from Didit directly, never from the member's browser. A test host without a Didit account gets a stand-in page, so the whole path can be tried without a real document.

**Out of scope.** Deciding what an answer means and who gets something for it (YoungAdult).

## Invariants

- **Didit-1.** The Didit section never stores or logs anything about an identity check, such as the birth date, the name or the document.
- **Didit-2.** The name on the document is never read, only whether Didit found that it differs from the member's legal name.
- **Didit-3.** Humans takes the result of an identity check only from Didit itself, never from the return link in the member's browser.
- **Didit-4.** Every answer from Didit says which member the identity check was started for, so one member's check cannot count for another.
- **Didit-5.** The stand-in for Didit never runs in production.
- **Didit-6.** In production, an identity check fails and never passes when the Didit key is missing.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any signed-in member, on a test host without Didit keys | Play their own stand-in check at `/Didit/Fake/{sessionId}`: choose the birth date, whether the name matches, and the answer |

Real checks are started by another section, which decides who may do so.

## Negative Access Rules

- A member **cannot** open or complete somebody else's stand-in check.
- Nobody **can** reach the stand-in page where the real Didit is connected.

## Concepts

- **Session**: one check of one person, on Didit's page.
- **Decision**: Didit's answer: pending (also while Didit reviews by hand), approved, or declined (also when abandoned or expired). It comes with the birth date and whether the name differs.
- **Stand-in** (fake): the test page that plays Didit's part. It is in English only, because no real member sees it.

## Triggers

- **Starting a check** sends Didit the member's account id, legal first and last name, language and return address.

## Architecture

**Owning services:** `DiditClient` (the real connection), `FakeDiditService` (the stand-in, in memory only)
**Owned tables:** none
**Caching:** none, on purpose: an answer holds personal data.

| Public interface | For |
|---|---|
| `IDiditService` | YoungAdult: start a check and read its decision |

What the code does on purpose, and a change could easily break:

- **The session id comes from the browser**, so only a GUID is ever put in a request to Didit.
- **Didit writes its statuses in different capitals**, such as "Approved" and "APPROVED". One we do not know counts as pending, never as approved.
- **An error never includes Didit's response**, because the response holds the birth date and name.
- **Didit decides when names differ**, by a threshold set in its own console.

## Reference

- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): what each service uses
