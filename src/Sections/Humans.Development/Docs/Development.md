<!-- freshness:triggers
  src/Sections/Humans.Development/**
  docs/design/screen-rules.md
  src/Humans.Web/Hosting/DevLoginControllerExclusionProvider.cs
  src/Humans.Web/Views/Account/Login.cshtml
-->

# Development

## Purpose

Development helps the people who build and test Humans. Everywhere, it shows how the app should look: colours, controls, shared widgets, screen rules, date formats and translations. Outside Production it also lets a tester sign in as an invented person, and fills an empty site with a believable association.

**What good looks like.** A designer or developer finds the shared part before building a second one. A tester opens a preview, signs in as a coordinator with one click and finds teams, shifts and people to work with.

**Deliberate choices.** The reference is open to every signed-in person, in every environment. The demo adds to whatever is there and never touches what it did not make. Demo data is made the way a member would make it, through each section's own rules.

**Out of scope.** What each section's demo says (that section), and looking inside a running site (Debug).

## Invariants

### Production stays clean

- **Development-1.** In Production nobody can sign in as somebody else.
- **Development-15.** In Production nothing creates test people or demo data.
- **Development-2.** Dev sign-in and demo seeding work only outside Production, and only with DevAuth enabled.
- **Development-16.** If Humans cannot tell which environment it runs in, it acts as if it is in Production.

### Nobody becomes Admin through a link

- **Development-3.** Dev sign-in grants an Admin session only on a developer's machine, in automated tests or in a pull request preview.
- **Development-4.** The Admin sign-in rule covers both the demo Admin and an existing Admin account.
- **Development-5.** A preview must have its own database before dev sign-in can grant an Admin session.

### Personas

- **Development-6.** A persona is the same account every time, except the guest: each guest sign-in makes a new one.
- **Development-7.** Every persona except the guest is marked as a fake account, so it stays out of the Consent Admin's queue.
- **Development-8.** Signing in as a persona first signs the documents the persona has not signed and lifts a suspension for missing consents.

### Demo data

- **Development-9.** The demo reads and changes only rows it made itself.
- **Development-10.** Running the demo twice adds nothing.
- **Development-11.** A demo reset retires the old demo records with the app's normal actions and then creates a fresh set.
- **Development-17.** A demo reset reports every old record that it could not retire.
- **Development-12.** The demo runs only when an Admin starts it, one run at a time.
- **Development-13.** A demo run stops before its first write when any section says it could reach the outside world, such as a live Google or MailerLite connection.

### Real people on a test site

- **Development-14.** The contact scrub empties only the contact fields and the emergency contact of every real account.
- **Development-18.** Every account that the contact scrub changes gets an audit entry.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any signed-in person, before their names are filled in too | Reads the reference pages, in every environment |
| Anyone, outside Production with dev sign-in on | Signs in as a persona or an existing person |
| Finance Admin | Seeds the demo budget |
| Camps Admin | Seeds the camp roles |
| Admin | Both, and builds or resets the demo and scrubs contacts at `/Development/Seed` |

Seeding always needs the two conditions of Development-2.

## Negative Access Rules

- Someone signed out **cannot** open the reference pages.
- A deleted or merged account **cannot** open the reference pages, because it can open nothing but its own status page.
- A member **cannot** see or use the seed page.
- Nobody **can** become Admin through dev sign-in on QA, because QA holds real Google Workspace data.

## Concepts

- A **persona** is a named test person. Every role has one, and so do a guest, someone without a name, a volunteer, two barrio leads, a coordinator and the city planning team.
- The **demo** is an invented association. Each section tells its part of the story.
- The **demo ledger** lists every row the demo made, by id only.
- A **generation** is one full build of the demo. A reset ends it and starts the next.

## Triggers

- **Choosing a persona on the sign-in page** signs the tester in as that persona, which is made first if it does not exist.
- **Pressing build or reset on the seed page** starts a background job.
- **A build or reset of the demo** shows its report on the seed page.
- **Pressing the contact scrub button** empties the contact details before the page returns.

Nothing here runs on a schedule or at start-up.

## Architecture

**Owning services:** `DevPersonaSeeder`, `DevelopmentCampRoleSeeder`, `ContactScrubber`, `DemoWorldRunner`
**Owned tables:** `demo_ledger`, outside Production only
**Caching:** none

| Route | Shows or does |
|-------|------|
| `/Development`, `/Components`, `/ScreenRules/{section?}`, `/DateFormats`, `/Translations` | The reference |
| `/dev/login/{persona}` | Signs in as a persona |
| `/dev/login/users`, `/dev/login/users/{id}` | Lists the first 100 people; signs in as one |
| `/Development/Seed` | Demo controls |
| `POST /Development/Seed/demo?reset=`, `/budget`, `/camp-roles`, `/scrub-contacts` | Runs that one |

It has no public interface: no section uses Development.

What the code does on purpose, and a change could easily break:

- QA and a preview both run as `Staging`. Only `docker-entrypoint.sh` can tell them apart, and it sets `DevAuth:AllowAdmin` in the same step that switches to the preview's own database. Setting it anywhere else opens QA.
- The sign-in page and the sign-in route ask the same method which personas exist, so no button leads to a refusal.
- In Production `DevLoginController` is removed from the app, by name. `DevSeedController` stays, and only its own check closes it.
- The member dashboard is shown as markup on the components page, because rendering it can close an assembly vote.
- The class name `DevPersonaSeeder` is stored with every signature it makes, so renaming it breaks that trail.
- The person without a name gets their names emptied at every sign-in, so the name form shows again.
- Reset tops up first and marks a row before retiring it, so a run cut short can be resumed.
- Demo people have addresses at `localhost`, which Email drops.
- The screen rules page shows the words of `docs/design/screen-rules.md` itself. A rule that can be seen has an example or a stated reason for having none.
- Every shared widget has a card on the components page, added and removed with the widget.

## Reference

- [Data model](data-model.md): the demo ledger
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which sections it uses, and for what
- [Demo and seed data](../../../../docs/seed-data.md): how to use the demo
