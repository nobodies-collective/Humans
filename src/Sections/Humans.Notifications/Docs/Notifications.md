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

### The bell

- **Notifications-1.** The bell counts only the person's own unread alerts, never the work that is waiting for them.
- **Notifications-2.** The bell, its popup, the inbox and an outside integration all show the same unread alerts.
- **Notifications-3.** Everybody gets their own copy of an alert, and reading it changes nobody else's.
- **Notifications-4.** Reading an alert never finishes the work behind it.
- **Notifications-13.** The work behind an alert can be finished without reading the alert.
- **Notifications-5.** The "Mark all read" button marks only the alerts that were on the page, never one that arrived later.

### Requests to act

- **Notifications-6.** A request to act is shown only while the section that owns the work still lists it for that person.
- **Notifications-7.** A failed read of a section’s waiting work never marks anything as read.
- **Notifications-8.** Sending an open request again updates its text; it does not make it unread again or change its date.
- **Notifications-9.** News is shown in the bell only if the person has in-app alerts turned on for its category.
- **Notifications-14.** A request to act is shown even if the person turned off in-app alerts for its category.

### Keeping and leaving

- **Notifications-10.** An alert disappears after 30 days, or at once when its section ends it.
- **Notifications-12.** When an alert disappears, the work behind it stays in the person's waiting work until the section that owns the work ends it.
- **Notifications-11.** An alert links only to pages inside Humans.
- **Notifications-15.** The page that an alert opens checks for itself whether the person may see it.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any signed-in human, before active membership too | Read, search and mark their own alerts; see their own waiting work |
| An integration or assistant acting for a person | Read that person's unread alerts and waiting work; change nothing |

## Negative Access Rules

- An Admin **cannot** see or mark another person's alerts, and neither can anyone else.
- A signed-out visitor **cannot** see any alert.
- An expired or ended alert, or one that belongs to somebody else, **cannot** be marked or followed.
- Opening a page **cannot** mark an alert as read; only a button or following the alert does.
- An integration **cannot** see the internal key of a request to act.

## Concepts

- **News** (Informational in the code): something that happened. The person can turn it off per category.
- **Request to act** (Actionable, also called a prompt): asks for something, once, while there is work to do.
- **Waiting work** (a meter): a live count from the section that owns the work, with a link. It can exist without any alert.
- **Read**: the person has seen their copy. **Ended**: the owning section says the matter is over.
- **Source**: the stored name for one kind of alert, declared by the section that sends it, with the category it belongs to.

## Triggers

- **When something happens that concerns a person**, the section it belongs to sends them an alert.
- **When the matter behind an alert is over**, the section that sent the alert ends it.
- **Sending an alert** does not send the email about the same event, which goes out separately.
- **Every night at 04:40**, alerts older than 30 days, alerts that ended over 7 days ago and open alerts of kinds that are no longer sent are deleted.
- **A data export** holds the person's alerts and when they were read, without the text of old group alerts and of kinds that are no longer sent.
- **Erasing a member** deletes their copies of alerts, every alert that nobody else has a copy of, and their name on the alerts they ended.
- **Merging accounts** moves the alerts to the surviving account.
- **Merging accounts** keeps an alert read if it was read on either account.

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
