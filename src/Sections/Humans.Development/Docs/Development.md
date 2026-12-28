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

- **Development-1.** Signing in as somebody else and creating test people work only outside Production.
- **Development-5.** A preview site works on its own copy of the database.
- **Development-19.** Demo data is never part of the app.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any signed-in person, before their names are filled in too | Reads the reference pages, in every environment |
| Anyone, outside Production with dev sign-in on | Signs in as a persona or an existing person |
| Camps Admin | Seeds the camp roles |
| Admin | Seeds the camp roles and scrubs contacts at `/Development/Seed` |

Dev sign-in and seeding work only outside Production, with DevAuth enabled.

## Concepts

- A **persona** is a named test person. Every role has one, and so do a guest, someone without a name, a volunteer, two barrio leads, a coordinator and the city planning team.

## Triggers

None.

## Architecture

**Owning services:** `DevPersonaSeeder`, `DevelopmentCampRoleSeeder`, `ContactScrubber`
**Owned tables:** none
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

- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which sections it uses, and for what
- [Seed data](../../../../docs/seed-data.md): what fills a database, and when
