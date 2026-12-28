---
name: "Pick the culture on purpose"
description: "Formatting a number or date into a string, attribute, key, URL or payload, or writing a format error message: pick the culture on purpose and name the expected format."
---

- **A machine reads it** (keys, URLs, payloads, HTML attributes, hidden inputs, audit details): `CultureInfo.InvariantCulture`.
- **A person reads it:** the current culture, or a `DateFormattingExtensions` or currency helper.
- **Rejecting a value for its format** (form, import, API): give the expected format with an example and say comma or dot. Build the example from the format the parser uses. Never a bare "bad format".

**Why:** a Spanish comma decimal in a `type="number"` renders empty and posts back wrong; people paste from Excel in either format.
