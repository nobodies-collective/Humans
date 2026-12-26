<!-- freshness:triggers
  src/Sections/Humans.Settings/**
  src/Sections/Humans.Camps/Services/CachingCampService.cs
  src/Sections/Humans.Events/Services/CachingEventService.cs
  src/Sections/Humans.Rideshare/Services/CachingRideshareService.cs
-->
<!-- freshness:flag-on-change
  The at-most-one-Active invariant, and "Settings mints event ids" — re-read both when the section's code changes.
-->

# Settings

## Purpose

Settings keeps the values that belong to the whole app rather than to any one section: the register of event cycles (which one is current, its calendar, its early-entry window, the one timezone every event is read in), and a small named-value store other sections use for flags that have no better home yet. It also owns the `/Settings` page, where every section that has something to configure puts a tab.

**What good looks like.** One current event at most, cycles that never overlap, every admin change named and audited, and every section that derived a date from an event told at once when it moves. The page knows nothing about any tab's contents.

**Deliberate choices.** Everything is held in memory and reloaded on every write, before the change listeners are told. No generic browser over the named-value store. Rows are never deleted in production; a cycle ends by going inactive. The admin list and form are not localized.

**Out of scope.** Section-specific knobs (Shifts' browsing switch, Workgroups' Drive root): those live in their own sections and contribute a tab here.

## Invariants

- **Settings-1.** There is one active event or none, but never more than one.
- **Settings-2.** Two events never overlap, each counted from the start of its build through the end of its strike.
- **Settings-3.** Every event has one gate-opening date.
- **Settings-10.** Strike never ends before the event does.
- **Settings-4.** Early entry to an event starts during the event's build period, before the gate opens.
- **Settings-5.** One timezone holds for every event and for every date the association works with.
- **Settings-6.** Only an Admin changes an event, the timezone or the retention period.
- **Settings-7.** Every change to an event, the timezone or the retention period is audited with the name of the Admin who made it.
- **Settings-8.** Temporary audit entries, old camp placements, gate scans, the Google sync log and records of Holded calls are deleted once they are older than the retention period.
- **Settings-9.** Each clean-up of old data is audited with the number of records deleted.

## Actors & Roles

| Actor | May |
|-------|-----|
| Member | See the active event's dates, and the tabs their own roles open |
| Admin | Make and change events, choose the active one, set the timezone and the retention period |

Who may see or change another tab is decided by the section that owns it.

## Negative Access Rules

- A member **cannot** see an event that is not active, unless a section opens it to them, such as camp registration.
- A member **cannot** change an event.
- An Admin **cannot** make a second event active through the event form.

## Concepts

- **Event**: one cycle, with a name, a gate-opening date, and the days of build, event and strike counted from it.
- **Active event**: the one the whole app works with.
- **Named value**: one key with one text value. The section that uses a key owns it: it decides what the value means and is the only one to write it.
- **Retention period**: how many days temporary data is kept; 365 unless an Admin changes it, and at least one.
- **Off season**: a switch on the event that says the cycle is over. The ticket and shift cards on the dashboard hide.
- **Settings tab**: a section's own part of the `/Settings` page.

## Triggers

- When an event or the timezone changes, Camps, Events and Rideshare are told at once.
- When a change is refused, nothing is saved and the form says why.
- **Every day at 03:45** the retention run asks Audit, City Planning, Gate, Google and Holded to delete what is older than the retention period.
- **When one section fails in the retention run**, the other sections still run and the job shows as failed.
- **Starting "Create next event"** fills the form with the details of last year's event, moved one year on.
- **Starting "Create next event"** creates nothing until the Admin saves the form.
- **An event made with "Create next event"** starts inactive.
- **Pressing "Make active" on an event** makes it the active one and the event that was active inactive, in one step.

## Architecture

**Owning services:** `Service` behind `CachingSettingsService`, `RetentionPeriodJob`
**Owned tables:** `settings_system_values`, `settings_events`
**Caching:** everything in memory, loaded at start-up and reloaded on every write.

| Public interface | For |
|---|---|
| `ISettingsService` | Reading events, the timezone and named values, and writing named values; most sections |
| `ISectionSettings` | A section with a tab on `/Settings` implements it |
| `IEventSettingsChangeListener` | A section that keeps dates derived from an event implements it (Camps, Events, Rideshare) |
| `IEventSettingsSeeding` | Demo and test data |

`IOrgTimeZone` and `IRetentionPeriodContributor` are in Base, so every section can use them.

What the code does on purpose, and a change could easily break:

- **The Admin check is on the route, not in the service.** Settings sits below Auth and can't ask who is Admin. A new way to write an event needs its own check.
- **Memory is reloaded before the other sections are told**, or they would read the old dates.
- **Reading the active event never goes to the database.** It is synchronous and uses only the copy in memory.
- **An event row is never deleted.** Other sections store its id. Nothing sets the status Deleted.
- **The timezone column on an event is a copy nobody reads.** The one that counts is the named value `Event:TimeZoneId`; without it, Europe/Madrid.
- **Every field of the event form must be posted.** A missing one would otherwise make a new event or reset a value.
- **Seeding writes no audit entry and does not check for overlap**, because there is no person behind it.
- **Changing a named value is not audited here.** The section that owns the key does that where it matters.

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table
