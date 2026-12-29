<!-- freshness:triggers
  src/Sections/Humans.Settings/Domain/**
  src/Sections/Humans.Settings/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Settings owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Settings data model

The rules are in [Settings.md](Settings.md).

## Setting

**Table:** `settings_system_values`

| Property | Type | Notes |
|----------|------|-------|
| Key | string(100) | PK; known keys are in `SettingKeys` |
| Value | string(1000) | Text; the section that owns the key reads it |

## EventSettings

One event cycle. Days are counted from the gate-opening date, which is day 0.

**Table:** `settings_events`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK; other sections store it |
| EventName | string(256) | |
| Year | int | The year of the gate opening |
| TimeZoneId | string(100) | A copy of the app-wide timezone; never read |
| GateOpeningDate | LocalDate | Day 0 |
| BuildStartOffset | int | First day of the build; normally negative, but not checked |
| EventEndOffset / StrikeEndOffset | int | Last day of the event and of strike |
| EarlyEntryStartOffset | int? | First early-entry day; null until set |
| GeneralEntryOpensAt | Instant? | Exact opening time for general admission. Null requires Gate review. |
| EarlyEntryClose | Instant? | After this, members can't sign up for early-entry shifts |
| EarlyEntryCapacity | jsonb | How many people may be in from each day, as a running total |
| BarriosEarlyEntryAllocation | jsonb? | The part of it kept for barrios |
| Status | EventSettingsStatus | Active, Inactive, Deleted (never set) |
| IsOffSeason | bool? | |
| CreatedAt / UpdatedAt | Instant | |

**Indexes:** Status
