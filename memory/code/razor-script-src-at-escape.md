---
name: "Use `&#64;` for `@` in script URLs"
description: "In `<script src>` URLs use `&#64;` for npm scopes (`@turf`, `@mapbox`) — `@@` gets mangled because `NonceTagHelper` claims every `<script>` tag."
---

```html
<script src="https://unpkg.com/&#64;turf/turf@7.1.0/turf.min.js"></script>
```

**Why:** the tag-helper attribute parser mishandles `@@` and splices in text from elsewhere on the page. Browsers decode `&#64;` when fetching. `<link>` tags are unaffected.
