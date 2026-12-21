---
name: "A slug URL also accepts the id"
description: "A slug-keyed URL must also accept the entity GUID in the same slot, looking up by Id when the slug doesn't match — new routes only; existing ones migrate opportunistically."
---

In the action: try the value as a slug, then `Guid.TryParse` and look up by id, then 404. Keep the service's two lookups separate; no `GetBySlugOrId`. Test the GUID path.

**Why:** slugs are edited, renamed and sometimes blank; the id is the durable identity and what logs and dashboards link with.

**Not covered:** public canonical pages where the slug is the stable name, and derived composite keys.
