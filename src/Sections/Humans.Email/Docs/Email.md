<!-- freshness:triggers
  src/Sections/Humans.Email/**
-->
<!-- freshness:flag-on-change
  Outbox queue/retry semantics, pause flag ownership, SDK-free composer/processor split, communication-preference rules (cleared rows, merge fold) and unsubscribe token rules — review when Email service/repository/entity change.
-->

# Email

## Purpose

**Purpose.** Email is Humans' gateway between members' inboxes and the rest of the system. Mail is full of complications — relay rate limits, retries, deduplication, branding that survives mail clients, unsubscribe law, per-category consent, GDPR — and no other section should have to handle them.

**Intention.** Sections hand Email finished content and a category (the member-to-member relay and the newsletter confirmation are the only messages Email writes itself); Email owns everything after: queue, wrap, deliver, retry and pause. Member choices are honoured before anything is sent, and every send is visible to admins.

**Vision.** A reliable, resilient, low-effort module that just works: mail goes out when and where it's needed, only to people who want or must get it, without tripping spam or "promotional" classification.

**Out of scope: bounces.** `Sent` means only that our mail server accepted the message. Humans does not read the mailbox where rejected mail comes back.

## Invariants

- **Email-1.** An email in a category that the member turned off is never sent.
- **Email-2.** System mail, campaign codes, and mail about your shift or your ticket for an active event can't be turned off.
- **Email-3.** A member who has not chosen gets every category except Marketing, which stays off until they opt in.
- **Email-4.** Every email in a category that the member can turn off has a link to unsubscribe.
- **Email-11.** An unsubscribe link works without signing in and opens only that person's communication preferences.
- **Email-26.** A newsletter signup counts only once the person presses Confirm on the page its email links to.
- **Email-28.** The newsletter signup form gives the same answer whether or not Humans knows the address.
- **Email-30.** For a confirmed newsletter signup, Humans keeps when and from where it came, until the account is erased.
- **Email-15.** A message between members goes through Humans: neither sees the other's address unless the sender chooses to show their own.
- **Email-22.** The email confirming that an account was erased leaves no record of the address.
- **Email-49.** Only the member and Admins can read the content of a member's mail.
- **Email-25.** Sent mail is deleted after 120 days.
- **Email-8.** Humans sends each message once.
- **Email-48.** Sections hand Email a finished message and its category; Email does everything after that.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Anyone with a valid unsubscribe link | Change that person's communication preferences |
| Anyone | Sign up for the newsletter (at most 5 a minute from one IP address) |
| Anyone with a newsletter confirmation link | Confirm that signup |
| Any signed-in human, before active membership too | See their own mail history; change their own preferences |
| Any active member | Message another member; preview an email they are writing and send it to themselves (at most 5 a minute) |
| Users Admin, Board, Admin | See the subject, status and date of another member's mail, and their preferences |
| Admin | Read the content of a member's mail; see the outbox and the template gallery; pause and resume sending; retry or discard mail; fill in missing daily counts |

## Concepts

- **Outbox message**: one email waiting, sent or failed.
- **Category**: what kind of mail it is. It decides whether the member can turn it off. The list is in the [data model](data-model.md#messagecategory).
- **Communication preference**: a member's email choice and in-app alert choice for one category. How the pages work is in [Communication preferences](features/communication-preferences.md).
- **Urgent**: mail somebody is waiting for, such as a sign-in link. It is sent straight away and goes ahead of other mail.
- **Facilitated message**: a message from one member, or a team, relayed by Humans. A message sent as a team belongs to Teams.

### Who writes an email

Each section writes its own emails; Email delivers them.

- **The sending section** builds the subject and content in its own internal `<Section>Emails` class, from its own translated texts, in the recipient's language. It names the recipient's user id, the category and a template name, and hands the message to `IEmailService`. It lists samples of its emails for the gallery with `IEmailPreviewContributor`.
- **Email** checks the recipient's preference, adds the branded frame and the unsubscribe footer, queues the message and sends it. It never looks a recipient up by address, so a sender that leaves out the user id skips the preference check and the member's history.
- **The emails Email writes** are the facilitated message, through `IEmailMessageFactory`, for its own page, Camps and Teams, and the newsletter confirmation.
- **A form where a person types an email** uses the shared composer. It has a preview, a "Send to me" button that sends a `[Test]` copy to the writer, and a line saying who will get it. From 25 recipients it warns and asks for confirmation. A form can set another limit.

## Triggers

None.

## Architecture

**Owning services:** `OutboxEmailService` (accepts mail), `EmailOutboxProcessor` (sends it), `EmailOutboxService` (outbox pages and personal data), `CommunicationPreferenceService`, `UnsubscribeService`, `NewsletterSignupService`, `EmailPreviewService`, `ComposerSelfSendService`
**Owned tables:** `email_outbox_messages`, `email_daily_send_counts`, `email_communication_preferences`, `email_newsletter_signups`
**Caching:** none.

| Public interface | For |
|---|---|
| `IEmailService` | Sending mail (every section that sends) |
| `IEmailMessageFactory` | The facilitated message (Camps, Teams) |
| `IEmailPreviewContributor` | A section's samples in the template gallery |
| `IEmailPreviewService` | Showing a System email in its frame without sending it (Governance, Surveys) |
| `ICommunicationPreferenceService` | Reading preferences (Users, Teams, Tickets, Notifications, MailingList, MailerLite, Debug) |
| `ICommunicationPreferenceWrite` | Recording a Marketing choice made elsewhere (MailerLite import, Tickets checkout) |
| `ICommunicationPreferenceLock` | Saying a category cannot be turned off (Tickets) |

What the code does on purpose, and a change could easily break:

- **Production always uses real SMTP**, even with no host set, so mail fails visibly instead of vanishing. Elsewhere, only an empty `Email:SmtpHost` selects the stub that sends nothing. The default host is a real relay, so removing the password is not enough.
- **Mail to `@localhost` and `@ticketstub.local` is marked sent and never leaves.** Test accounts use these addresses.
- **An email interrupted mid-send is not sent again.** Our mail server may already have it, so after five minutes it shows as failed until an Admin retries or discards it.
- **There is one second between messages**, because the relay limits the rate.
- **Category names are stored and are inside unsubscribe links.** Never rename one.
- **The data protection purposes and content of unsubscribe and newsletter links never change**, or links already in inboxes stop working.
- **One-click unsubscribe has no anti-forgery check.** Mail apps call it directly, as RFC 8058 requires. A bad link gets a 400 there, and a 404 on the page.
- **The `Feedback-ID` header** names the template, campaign, category and sender, in that order, so Google Postmaster can show where spam reports come from.
- **`DoNotPersist` is only for the erasure confirmation.** It skips the outbox, retries and duplicate check, and logs only the template name.
- **An empty choice on an old preference row** means the category's default, not "opted in".
- **Styles are written inline when the frame is added**, because many mail apps drop style blocks. Typed styles are removed first, because a style can load a tracking image.

## Reference

- [Routes](routing.md): pages and actions
- [Data model](data-model.md): tables, fields and categories
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [communication preferences](features/communication-preferences.md), [outbox](features/email-outbox.md)
