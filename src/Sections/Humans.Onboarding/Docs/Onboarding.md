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

### Reaching the app

- **Onboarding-1.** A new account becomes Active when the person supplies their burner name and legal first and last names.
- **Onboarding-2.** The [shared account access rule](../../../../docs/architecture/design-rules.md#account-access) applies.
- **Onboarding-3.** Being in the Volunteers team never decides whether somebody reaches the app.
- **Onboarding-4.** A signed-in person without the required names is sent to the name form, however their account was made; signing in itself is never refused for it.
- **Onboarding-5.** An account that is not Active goes to one place for its state: the guided flow, the pending deletion, or the account status page.
- **Onboarding-6.** `/Welcome` is open to everyone; it sends a signed-in active member to the shifts and any other signed-in person to the guided flow.

### The guided flow

- **Onboarding-7.** The steps are names, shifts and consents, and only the shifts step is optional.
- **Onboarding-8.** The flow is finished when the names are filled in and every document the Volunteers team requires is signed.
- **Onboarding-9.** Someone who has signed any document before skips the shifts step.
- **Onboarding-10.** The name form is filled in only from the person's saved profile, never from their Google account, and saving it changes nothing else in the profile.
- **Onboarding-11.** Taking a shift here follows the same rules as anywhere else in Shifts.
- **Onboarding-12.** Someone suspended for missing consents who has nothing left to sign gets their access back.

### Joining the Volunteers team

- **Onboarding-13.** A person joins the Volunteers team once their names are filled in and every document it requires is signed, unless they are suspended, rejected or waiting for deletion.
- **Onboarding-14.** Neither the Consent Admin's review nor a Colaborador or Asociado application holds this back.

### Rejecting a signup

- **Onboarding-15.** Only a Consent Admin, Users Admin, Board member or Admin rejects a signup.
- **Onboarding-16.** A rejection closes the account's access, takes the person out of the Volunteers team at once, and is audited with the reviewer and the reason.
- **Onboarding-17.** The rejected person is told by email and by notice, in their own language; a message that fails does not undo the rejection.
- **Onboarding-18.** A rejection that stopped halfway can be repeated and finishes with the reason first given; a finished one cannot be repeated.

### Changing one's mind

- **Onboarding-19.** Someone the Consent Admin has not cleared who saves their profile withdraws their own pending deletion request; a cleared member's request stands.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Visitor | Reads `/Welcome` and signs up |
| Anyone signed in, not yet active | Fills in names, takes or skips a shift, signs documents |
| Consent Admin | Rejects a signup from Consent's review queue |
| Users Admin | Rejects a signup from the member's admin page |
| Board, Admin | Both |

## Negative Access Rules

- Someone without the required names **cannot** open the app, whatever roles they hold.
- A suspended, rejected, deleted or merged account **cannot** use the guided flow to get back in or to take a shift.
- A Consent Admin **cannot** vote on or decide a Colaborador or Asociado application.
- Nobody **can** approve a volunteer by hand.

## Concepts

- The **guided flow** is `/OnboardingWidget`: it works out the step somebody is on and sends them there.
- The **access gate** is the check of the account's state on every page.
- The **name gate** is the check that the required names are filled in. It runs before the access gate.
- The **guest dashboard** at `/Guest` is for people who finished the flow. Only Email's communication preferences page links to it.

## Triggers

- **Saving names:** the account becomes Active, and the flow moves to the shifts.
- **Everything signed and names filled in:** the Consent Admin's review becomes pending, and the next team sync adds the person to Volunteers.
- **Rejecting a signup:** access closes, the person leaves Volunteers, and gets an email and a notice.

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
