# Scanner — Target Shape

## 1. What the section does

Two camera tools for the people who run ticketing, used from a phone or a laptop.

The first reads a barcode and shows what it says. Nothing leaves the device; the list of
decoded values lives in the page and is gone on reload. It exists so staff can see what a
vendor's ticket stub actually encodes without opening the vendor's dashboard.

The second answers "whose ticket is this?" for one barcode, scanned or typed: the holder's
name and email, the ticket type, its status, and — for a voided ticket — who it went to and
when. When the ticket belongs to a known member, the card also shows what the door needs to
know about that person: from which date they may enter early and why, whether they have
already checked in this event and which required consents they still have to sign. Only this event's
tickets are looked up.

Neither tool marks anyone as arrived. Admission is the Gate section's job.

## 2. The shapes

| Question shape | Asked by | Answered by |
|---|---|---|
| "Which tools are here?" | the admin sidebar's own Scanner group | `GET /Scanner` |
| "What does this barcode encode?" | ticket staff, camera in hand | `GET /Scanner/Barcode` + `barcode.js`, browser only |
| "Whose ticket is this, and what does the door need to know about them?" | ticket staff, camera or keyboard | `GET /Scanner/Tickets` (the page) + `GET /Scanner/Tickets/Card?barcode=` (the answer, one partial) |

Two question shapes, one landing page. The second shape is one question with one answer,
and its cross-section reads assemble one card.

Vocabulary: none of its own. The card speaks Tickets' `TicketStubInfo`/`TicketAttendeeStatus`,
EarlyEntry's `EarlyEntryRosterRow` and Settings' `EventSettingsInfo`.

## 3. Structure

The shapes imply what is built: one controller that translates a barcode into a card, one
render model for that card, one partial that draws it, two pages that share one camera-pane
partial and the camera module, and the camera module itself with a thin ticket-lookup wrapper over it. No service
layer — the section has no business rule of its own to enforce once, only reads to
compose. No repository, no tables, no cache: every read goes through the owning section's
interface, which already caches where it should.

## 4. Invariants

- Every route requires the `ScannerAccess` policy (TicketAdmin, Board, Admin, or the
  gate-terminal account by well-known id): `src/Sections/Humans.Scanner/Controllers/ScannerController.cs:18`,
  policy body at `src/Humans.Web/Authorization/AuthorizationPolicyExtensions.cs:63`.
- `/Scanner/Barcode` never sends a decoded value to the server: decoded values go only to the
  page list or the `onHit` callback (`src/Sections/Humans.Scanner/wwwroot/js/scanner/barcode.js:54`),
  and `Barcode.cshtml` passes no callback.
- The card lookup writes nothing: no check-in, no participation, no ticket state, no audit
  row. Every action is a GET (`src/Sections/Humans.Scanner/Controllers/ScannerController.cs:38`
  is the only one that reads data) and the controller injects only read interfaces.
- Only orders flagged as the current event are searched
  (`src/Sections/Humans.Tickets/Services/TicketQueryService.cs:78`); a blank barcode yields the
  not-found card without echoing a code (`src/Sections/Humans.Scanner/Controllers/ScannerController.cs:42`).
- Door context is assembled only when the ticket has a matched member
  (`src/Sections/Humans.Scanner/Controllers/ScannerController.cs:56`); otherwise every
  per-person field is null. An empty pending-consents list means "all signed" and is
  distinct from null.
- Check-in is read for the active event year only
  (`src/Sections/Humans.Scanner/Controllers/ScannerController.cs:67`).
- Only the latest ticket lookup may replace the card, and a redirect is a failure, never a card
  (`src/Sections/Humans.Scanner/wwwroot/js/scanner/tickets.js:22`).
- The camera stream is stopped on Stop, on page hide and before unload
  (`src/Sections/Humans.Scanner/wwwroot/js/scanner/barcode.js:277`).

## 5. Seams

- **Vendor verification.** The barcode spec's follow-up — ask the vendor whether a ticket is
  valid or already used — is unbuilt. It would be a new tool with its own route, never a
  server round-trip added to `/Scanner/Barcode`.

## 6. Deliberately not done

- **No service class.** A `ScannerService` would hold one method that the controller action
  already is. Composition of other sections' reads is translation, not a rule.
- **No caching decorator.** Every read is served by the owning section's cache; a Scanner
  cache would cache a cache and duplicate its invalidation.
- **Not merged into Gate.** Gate decides entry and writes an admission record; Scanner looks
  and never writes. The negative invariant is worth a separate section.
- **No Contracts leaf.** Nothing outside the section names a Scanner type.
- **No check-in from either tool**, ever. The spec, the section doc and the page copy all say
  so; the constraint is the section's reason to exist apart from Gate.

## Load-bearing weirdness

- **`Humans.Scanner.csproj` references the `Humans.Tickets` section project, not only its
  Contracts leaf.** The `<vc:ticket-stub>` tag helper is generated from the component type,
  which lives in the section project; a leaf-only reference renders the element as inert
  literal markup with a green build.
- **`Section.Register` is empty and the type still matters.** Implementing `ISection` is
  what makes the assembly a section for discovery and routing.
- **`ScannerAccess` admits the gate-terminal account, but that account never reaches
  `/Scanner/*`.** A route-restriction middleware in Shell bounces it to `/Gate`. The policy
  is shared with Tickets' onsite roster and Gate's read routes, so it stays as is.
- **`_ViewImports.cshtml` must `@addTagHelper *, Humans.Tickets`.** A section's views do not
  inherit Shell's imports; without the line the stub renders as literal markup, silently.
## History

| Run | Date | Headline | PR |
|---|---|---|---|
| 1 | 2026-09-06 | First doctoring: five stale doc claims, one false page string, three unpinned invariants | peterdrier/Humans#1608 |
| 2 | 2026-10-20 | Re-doctor: stale page-render test, provide badge localized, target catches up with the Settings cutover, one camera pane | peterdrier/Humans#2048 |
