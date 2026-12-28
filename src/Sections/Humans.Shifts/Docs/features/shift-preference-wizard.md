<!-- freshness:triggers
  src/Sections/Humans.Shifts/Controllers/ShiftProfileController.cs
  src/Sections/Humans.Shifts/Models/ShiftViewModels.cs
  src/Sections/Humans.Shifts/Views/ShiftProfile/ShiftInfo.cshtml
  src/Sections/Humans.Shifts/Domain/VolunteerEventProfile.cs
-->
<!-- freshness:flag-on-change
  The preference wizard journey or its persistence contract changed.
-->

# 33 — Shift Preference Wizard

Signed-in volunteers edit their own preferences at `/Shifts/ShiftInfo`, reached from their profile or the dashboard setup card. The three-step form gives coordinators skills, work-style and language information for matching people to work.

## User Stories

### US-33.1: Set Shift Preferences via Wizard
Move through Skills, Work Style and Languages with Back/Continue controls and progress dots. Choose preferred rota tags during Work Style when tags exist. Save the whole form on the final step and return later to revise the saved choices; a time preference is optional.

### US-33.2: Accessible Wizard Interactions
Use focusable chips and time-preference cards with Space or Enter. Skill/language chips expose their checkbox state through `role="checkbox"` and `aria-checked`; toggle switches and tag choices use checkbox inputs.

## Functional Contract

Saving with an unknown tag is refused: neither the tags nor the profile change. Saving with no tags clears the saved ones.

### The choices

| Step | Choices |
|---|---|
| Skills | Bartending, First Aid, Driving, Sound, Electrical, Construction, Cooking, Art, DJ, Other |
| Work style | Sober Shift, Work In Shade, Quiet Work, Physical Work OK, No Heights |
| Time of day | One of Early Bird, Night Owl, All Day, No Preference |
| Languages | English, Spanish, German, French, Italian, Portuguese, Catalan, Other |

- The time of day may be left empty. "No Preference" is a real answer and is saved as one.
- "Other" takes a text of at most 200 characters, stored behind `Other:`.
- The English words above are what is stored, whatever language the page is in. A stored value that is no longer a choice survives saving.

Food answers belong to Cantina and medical information to Users, rather than this form.

## Related Features

- [Shift Management](shift-management.md)
- [Dietary Nudge](../../../Humans.Cantina/Docs/features/dietary-nudge.md)
- [Dashboard setup card — nobodies-collective/Humans#273](https://github.com/nobodies-collective/Humans/issues/273)
