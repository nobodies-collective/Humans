<!-- freshness:triggers
  src/Sections/Humans.Notifications/**
-->
<!-- freshness:flag-on-change
  Notification fan-out semantics, meter-vs-stored distinction, owner eligibility, and inbox state machine — review when Notifications services/entities/controller change.
-->

# Notifications

## Purpose

Notifications is the bell: it tells each person what happened that concerns them, and shows the work waiting for them.

**What good looks like.** The number on the bell is the number of alerts you have not read, and nothing else. Zero means you have read everything, not that all your work is done. Every alert leads to the page where you can act. When somebody else finishes the work first, the alert about it goes away.

**Deliberate choices.** Alerts and work are kept apart: reading an alert never finishes the work behind it. The section that owns the work decides who can do it and when it is over, and Notifications asks it every time instead of keeping its own copy. When a section cannot be asked, the inbox says it is incomplete and never shows a false zero. News can be turned off per category, but a request to act cannot. Alerts are temporary; they are not a record.

**Out of scope.** Email and the choice of what to receive (Email), system faults (Problems), and the audit log.

How work and alerts are divided is in [Notification board](features/notification-board.md).

## Invariants

- **Notifications-1.** The bell counts only the person's own unread alerts, not the work waiting for them.
- **Notifications-4.** Reading an alert never finishes the work behind it.
- **Notifications-6.** A request to act is shown only while its section still lists the work for that person.
- **Notifications-9.** A person can turn off news per category, but a request to act is always shown.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any signed-in human, before active membership too | Read, search and mark their own alerts; see their own waiting work |
| An integration or assistant acting for a person | Read that person's unread alerts and waiting work; change nothing |

## Concepts

- **News** (Informational in the code): something that happened. The person can turn it off per category.
- **Request to act** (Actionable, also called a prompt): asks for something, once, while there is work to do.
- **Waiting work** (a meter): a live count from the section that owns the work, with a link. It can exist without any alert.
- **Read**: the person has seen their copy. **Ended**: the owning section says the matter is over.
- **Source**: the stored name for one kind of alert, declared by the section that sends it, with the category it belongs to.

## Triggers

None.

## Architecture

**Owning services:** `NotificationEmitter` (sends), `NotificationService` (ends, account merges), `NotificationInboxService` (inbox, marking, personal data), `NotificationMeterProvider` (waiting work)
**Owned tables:** `notifications`, `notification_recipients`
**Caching:** none across requests; waiting work is asked for once per request.

| Public interface | For |
|---|---|
| `INotificationEmitter` | Sending an alert |
| `INotificationAutoResolve` | Ending one when the work is done |
| `INotificationSourceContributor` | Declaring the kinds of alert a section sends |
| `INotificationMeterContributor` | A section's waiting work and who can do it |
| `INotificationInboxRead` | A person's alerts and work, for the machine API (Backdoor) |

What the code does on purpose, and a change could easily break:

- **A request to act needs a key**, or it is refused and logged. The key ties it to the owner's work; end the old one before starting a new one for the same key.
- **Source names are stored.** Never rename one. When a kind of alert stops, keep its name declared as retired, or old rows cannot be cleaned up.
- **The emitter cannot use Teams or the role service.** Both use the emitter, so it would go in a circle. Senders work out the recipients.
- **Work is asked for only when there is something to check.** A header with no open request skips it.
- **Titles over 200 characters are shortened** and the full title is put in the text, which holds 2,000.
- **Old group alerts are never shown.** They have no personal copy to mark read.

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [inbox](features/notification-inbox.md), [board](features/notification-board.md), [machine API](features/notification-api.md)
