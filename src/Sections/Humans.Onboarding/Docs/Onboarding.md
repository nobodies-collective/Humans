<!-- freshness:triggers
  src/Sections/Humans.Onboarding/**
  src/Sections/Humans.Onboarding.Contracts/**
  src/Sections/Humans.Users/Services/HumanLifecycleService.cs
  src/Sections/Humans.Users/Services/ProfileService.cs
  src/Sections/Humans.Users/Services/UserService.cs
  src/Sections/Humans.Users/Services/AccountProvisioningService.cs
  src/Sections/Humans.Consent/Services/**
  src/Sections/Humans.Governance/Services/ApplicationDecisionService.cs
  src/Sections/Humans.Teams/Services/TeamService.cs
  src/Humans.Web/Controllers/AccountController.cs
  src/Sections/Humans.Users/Controllers/ProfileController.cs
  src/Humans.Web/Authorization/MembershipRequiredFilter.cs
  src/Humans.Web/Authorization/NameRequiredFilter.cs
  src/Sections/Humans.Shifts/Services/ShiftSignupService.cs
  src/Sections/Humans.Shifts/Controllers/ShiftsController.cs
  src/Sections/Humans.Governance/Views/**
  src/Sections/Humans.Consent/Section.cs
  src/Sections/Humans.Consent/Controllers/**
  src/Sections/Humans.Users/Controllers/UsersAdminController.cs
-->
<!-- freshness:flag-on-change
  Onboarding orchestration across Profile/Consent/Governance/Teams and the membership gate — review when OnboardingService or any of its cross-section dependencies change.
-->

# Onboarding

## Purpose

Humans is a large application, and most people meeting it are volunteers for an event. Onboarding welcomes people who are new to *using* Humans, whether or not their account is new (buying a ticket or joining the mailing list can create one), and gets them going without showing them the whole app at once: a short guided flow collects what the association needs to let them in, then points them at places they can help.

Where it points them depends on what the association needs right now. The shifts step exists because staffing shifts was the pressing need; off-season the better destination may simply be what is going on. Shifts stays one possible destination, not the definition of done.

**What good looks like.** Somebody new gives their names, signs what they must and finds something to do in a few minutes. Coming back later, they land on the step they still need and never repeat one they finished.

**Deliberate choices.** Names open the app and signatures open the Volunteers team; nobody approves either by hand. The shifts step can be skipped.

**Out of scope.** Storing profiles, account states and deletions (Users), documents, signatures and the review queue (Consent), who may take which shift (Shifts), and Colaborador and Asociado applications (Governance).

## Invariants

- **Onboarding-1.** A new account becomes Active when the person supplies their burner name and legal first and last names.
- **Onboarding-13.** The Volunteers team holds everyone whose names are filled in and who signed every document it requires.
- **Onboarding-14.** Neither the Consent Admin's review nor a Colaborador or Asociado application holds back joining the Volunteers team.
- **Onboarding-7.** The steps are names, shifts and consents, and only the shifts step can be skipped.
- **Onboarding-16.** A rejected person loses access and leaves the Volunteers team at once, and is told.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Visitor | Reads `/Welcome` and signs up |
| Anyone signed in, not yet active | Fills in names, takes or skips a shift, signs documents |
| Consent Admin, Board | Rejects anyone, on Consent's review page |
| Users Admin | Rejects anyone, on the member's admin page |
| Admin | Both |

## Concepts

- The **guided flow** is `/OnboardingWidget`: it works out the step somebody is on and sends them there.
- The **access gate** is the check of the account's state on every page.
- The **name gate** is the check that the required names are filled in. It runs before the access gate.
- The **guest dashboard** at `/Guest` is for people who finished the flow. Only Email's communication preferences page links to it.

## Triggers

None.

## Architecture

**Owning services:** `OnboardingService`
**Owned tables:** none
**Caching:** none

| Public interface | Used by |
|---|---|
| `IOnboardingIntake` | Consent and Users, to report a signature or a saved profile and to reject a signup |
| `IOnboardingShiftsStep` | Shifts, which fills the shifts step with its own list |

What the code does on purpose, and a change could easily break:

- `ProfileService` and `ConsentService` never call Onboarding; the controller reports the write after it is saved. The other way round would be a circle.
- The contracts are their own project because Consent uses them while Onboarding uses Consent. It may not reference any other section.
- Saving names never depends on what is signed. Such a check would send people back and forth between the two gates forever.
- `/Welcome` looks at the account's state, not at the step somebody is on.
- A document that cannot be loaded sends the person home with an error, because sending them back to the flow would loop.
- The three name labels live in `SharedResource`: form labels cannot read a section's own texts.
- `VolunteerApproved` stays declared as an audit action and a notification source although nothing writes it: stored rows still use it.

## Reference

- [Onboarding pipeline](features/onboarding-pipeline.md): the guided flow step by step
- [Volunteer status](features/volunteer-status.md): how access, setup and team membership differ
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which other sections it uses
