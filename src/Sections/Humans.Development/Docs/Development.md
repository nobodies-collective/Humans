<!-- freshness:triggers
  src/Sections/Humans.Development/**
  docs/design/screen-rules.md
  src/Humans.Web/Hosting/DevLoginControllerExclusionProvider.cs
  src/Humans.Web/Views/Account/Login.cshtml
-->

# Development

## Purpose

Development helps the people who build and test Humans. Everywhere, it shows how the app should look: colours, controls, shared widgets, screen rules, date formats and translations. Outside Production it also lets a tester sign in as an invented person.

**What good looks like.** A designer or developer finds the shared part before building a second one. A tester opens a preview and signs in as a coordinator with one click.

**Deliberate choices.** The reference is open to every active member, in every environment. Demo data is not in the app at all: [`Humans.DemoData`](../../../../tests/Humans.DemoData/README.md) starts the app with it.

**Out of scope.** Demo data (`Humans.DemoData`), and looking inside a running site (Debug).

## Invariants

### Production stays clean

- **Development-1.** In Production nobody can sign in as somebody else, and nothing creates test people.
- **Development-2.** Dev sign-in and seeding work only outside Production, and only with DevAuth enabled.
- **Development-16.** If Humans cannot tell which environment it runs in, it acts as if it is in Production.

### Nobody becomes Admin through a link

- **Development-3.** Dev sign-in grants an Admin session only on a developer's machine, in automated tests or in a pull request preview.
- **Development-4.** The Admin sign-in rule covers both the demo Admin and an existing Admin account.
- **Development-5.** A preview must have its own database before dev sign-in can grant an Admin session.

### Personas

- **Development-6.** A persona is the same account every time, except the guest: each guest sign-in makes a new one.
- **Development-7.** Every persona except the guest is marked as a fake account, so it stays out of the Consent Admin's queue.
- **Development-8.** Signing in as a persona first signs the documents the persona has not signed and lifts a suspension for missing consents.

### Real people on a test site

- **Development-14.** The contact scrub empties only the contact fields and the emergency contact of every real account.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any active member | Reads the reference pages, in every environment |
| Anyone, outside Production with dev sign-in on | Signs in as a persona or an existing person |
| Camps Admin | Seeds the camp roles |
| Admin | Seeds the camp roles and scrubs contacts at `/Development/Seed` |

Seeding always needs the two conditions of Development-2.

## Negative Access Rules

- A member **cannot** see or use the seed page.

## Concepts

- A **persona** is a named test person. Every role has one, and so do a guest, someone without a name, a volunteer, two barrio leads, a coordinator and the city planning team.

## Triggers

- **Choosing a persona on the sign-in page** signs the tester in as that persona, which is made first if it does not exist.
- **Pressing the contact scrub button** empties the contact details before the page returns.

Nothing here runs on a schedule or at start-up.

## Architecture

**Owning services:** `DevPersonaSeeder`, `DevelopmentCampRoleSeeder`, `ContactScrubber`
**Owned tables:** `demo_ledger`, outside Production only; nothing uses it and it will be dropped
**Caching:** none

| Route | Shows or does |
|-------|------|
| `/Development`, `/Components`, `/ScreenRules/{section?}`, `/DateFormats`, `/Translations` | The reference |
| `/dev/login/{persona}` | Signs in as a persona |
| `/dev/login/users`, `/dev/login/users/{id}` | Lists the first 100 people; signs in as one |
| `/Development/Seed` | The buttons below |
| `POST /Development/Seed/camp-roles`, `/scrub-contacts` | Runs that one |

It has no public interface: no section uses Development.

What the code does on purpose, and a change could easily break:

- QA and a preview both run as `Staging`. Only `docker-entrypoint.sh` can tell them apart, and it sets `DevAuth:AllowAdmin` in the same step that switches to the preview's own database. Setting it anywhere else opens QA.
- The sign-in page and the sign-in route ask the same method which personas exist, so no button leads to a refusal.
- In Production `DevLoginController` is removed from the app, by name. `DevSeedController` stays, and only its own check closes it.
- The member dashboard is shown as markup on the components page, because rendering it can close an assembly vote.
- The class name `DevPersonaSeeder` is stored with every signature it makes, so renaming it breaks that trail.
- The person without a name gets their names emptied at every sign-in, so the name form shows again.
- The screen rules page shows the words of `docs/design/screen-rules.md` itself. A rule that can be seen has an example or a stated reason for having none.
- Every shared widget has a card on the components page, added and removed with the widget.

## Reference

- [Data model](data-model.md): the table that is left
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which sections it uses, and for what
- [Seed data](../../../../docs/seed-data.md): what fills a database, and when
