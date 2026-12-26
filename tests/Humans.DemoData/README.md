# Demo data

A program that starts the real app, already lived in for two years: people, teams, events, shifts, tickets, money,
barrios and their map, the store, lifts, meetings, food, the programme, assemblies, working groups, surveys, tasks and
issues. It is not part of the app and never ships.

```bash
dotnet run --project tests/Humans.DemoData                    # ten weeks before the event; keeps its data
dotnet run --project tests/Humans.DemoData -- --at empty      # a new install with one admin
dotnet run --project tests/Humans.DemoData -- --fresh         # wipe that case and fill it again
dotnet run --project tests/Humans.DemoData -- --throwaway     # keep nothing after it stops
```

Three tools open the app on it: `tools/look-audit/local.sh` for pictures of a change, the browser checks in
`tests/e2e/screens`, and the localization sweep in `tests/Humans.Integration.Tests`.

It needs Docker. It prints the address, and `/dev/login/users` signs you in as anyone. The first start takes minutes;
later ones take seconds.

It is cut off from the outside: its own Postgres container, no mail, no scheduled jobs, and every call to another
service fails. It takes no connection string, so it cannot touch QA or production.

## How it makes data

`Telling/Story.cs` plays every `Scene` in order of day, counted from the day the gate opens. The app's clock follows the
story, then the app starts again at the real time.

- **People do things.** `world.BrowseAsync(person)` opens pages and sends forms; `world.AsAsync(person, …)` calls a
  service as that person. Permissions, checks, audit entries and mail are the app's own.
- **The app does the rest.** `world.RunJobAsync("teams-system-sync")` runs a real job on the story's day.
- **Nothing goes past the services.** Repositories, DbContexts and entities are a build error here (HUM0076).
- **A refusal stops the story.** So does a page that fails. When a change to the app breaks a scene, fix the scene or
  the app.
- **Others are pretended**, in `Host/`: the legal texts' repository, the roads a lift drives, a ticket shop whose books
  sometimes disagree, a post office that can refuse an address, an assistant that only knows the answers in
  `Agent/AgentPlans.cs`, and Holded, Stripe and Pleo, which keep books of their own that the story writes in too. A call
  they don't know stops the story.

## Adding to it

One folder per area. The `…Plans` file says who and what; the `…Scenes` file plays it. Put new scenes in `Story.Scenes`.
Things are found again by name: `world.Cast.Add("order:gift", id)`, then `world.Cast.Id("order:gift")`.

The event's day moves with today, so its texts name no weekday or month.

Named people (`People/NamedPeople.cs`) are the ones a story needs, like the treasurer; the crowd is `person-001` and up.

Not here: the old Ticket Tailor orders, because nothing in the app can make them any more.

## The list of pages

`--pages <file>` writes, once the app is open, where it is, who is in it by role, the records by name, and every page with
somebody who may open it and words it must show. That is what the tools read; a kept demo can write it too.

Pages come from the app's own routes. One whose address names a record (`/Teams/{slug}`) needs a line in
`Pages/PageExamples.cs`: which record of the story, who opens it, what it shows. Without one it is on the list as a gap, and
the browser checks fail.

The demo's host adds headers to every answer: `X-Screen-Action`, `-Result`, `-Actor` and `-Culture` say which action
answered, how, to whom and in what language. A request with `X-Screen-Language: es` is answered in Spanish, whatever the
person chose.

## Being moved in

The app still has its own demo stories (`Services/Demo/` in the sections). They move here area by area and then go. Add
nothing to a story whose area is already here.
