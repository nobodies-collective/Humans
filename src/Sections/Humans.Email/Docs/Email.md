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

**Out of scope: bounces.** `Sent` means only that our mail server accepted the message. Humans does not read the mailbox where rejected mail comes back (Peter, 2026-12-23, nobodies-collective/Humans#110).

## Invariants

### What a member receives

- **Email-1.** An email in a category that the member turned off is never sent.
- **Email-2.** System and Campaign Codes mail is always sent, so it has no unsubscribe link and cannot be turned off.
- **Email-33.** An email that has no category is treated in the same way as System mail.
- **Email-3.** A member who has not chosen gets every category except Marketing, which stays off until they opt in.
- **Email-4.** Every email in a category that the member can turn off has a link to unsubscribe.
- **Email-34.** The unsubscribe button in a mail app works for every email in a category that the member can turn off.
- **Email-5.** Mail to an address with no account behind it, such as a sign-up link or a camp's contact address, has no preference to check and no unsubscribe link.
- **Email-6.** A member with a matched ticket cannot turn Ticketing off on the preferences pages, but the unsubscribe button in their mail app still does.
- **Email-7.** Turning off email from other members stops messages written to them by a member or by a team.
- **Email-31.** Turning off email from other members does not stop mail that a coordinator sends to the people on a rota, because that is shift mail.
- **Email-8.** Humans never sends the same message twice, unless somebody sends it again by hand.
- **Email-32.** If Humans cannot tell whether a message left, the message waits until an Admin decides.

### Preferences and unsubscribe links

- **Email-9.** Every change to a communication preference is audited, with the channel it came through.
- **Email-35.** When a signed-in member changes a preference on a preferences page, the audit entry names them as the person who did it.
- **Email-10.** The date a member first opted in to a category is never overwritten.
- **Email-11.** An unsubscribe link works without signing in, for 90 days, and opens nothing but that person's communication preferences.
- **Email-12.** If you open the communication preferences page from an unsubscribe link while signed in, the page changes your own preferences.
- **Email-13.** An unsubscribe link for an account that was merged works on the surviving account.
- **Email-36.** An unsubscribe link for an erased account is refused.
- **Email-14.** An old campaign unsubscribe link still works, but only turns off Marketing.

### Newsletter signup

- **Email-26.** A newsletter signup creates no account and changes no preference until the person presses Confirm on the page its email links to, because only that proves the address.
- **Email-37.** Opening the link in a newsletter signup email does not confirm the signup, because mail scanners open links too.
- **Email-27.** If a person turns off a mail category between signing up for the newsletter and confirming, it stays off after they confirm.
- **Email-38.** Confirming the same newsletter signup again changes nothing.
- **Email-39.** The confirmation link of a newsletter signup works for 7 days.
- **Email-28.** The newsletter signup form gives the same answer whether or not Humans knows the address.
- **Email-40.** The newsletter signup form sends a new confirmation link each time.
- **Email-41.** An erased address cannot be signed up for the newsletter.
- **Email-29.** An address an account holds unconfirmed never signs that account up.
- **Email-30.** For a confirmed newsletter signup, Humans keeps when and from where it was sent in and confirmed, until the account is erased.
- **Email-42.** For a newsletter signup that is never confirmed, Humans keeps nothing except the email that it sent.

### Messages between members

- **Email-15.** A member who sends another member a message through Humans cannot see the recipient's address.
- **Email-43.** The recipient of a message from another member sees the sender's address only if the sender shares it.
- **Email-16.** A member cannot send a message to themselves, to a deleted account, or to someone who turned off email from other members.
- **Email-44.** Whether a member may write to another member is checked again when the message is sent.
- **Email-17.** Every message between members is audited, naming both.

### Sending

- **Email-18.** Pausing the sending of email holds all queued mail, urgent mail included, until an Admin resumes it.
- **Email-19.** A failed email is tried up to ten times, waiting longer each time, and then stays on record until an Admin retries or discards it.
- **Email-20.** Mail that was accepted by the mail server is never marked failed because of something that went wrong afterwards.
- **Email-21.** An overlong subject is shortened, and the full subject is put in the body.
- **Email-22.** The email confirming that an account was erased is sent directly and leaves no record of the address, so it is never retried and ignores the pause.
- **Email-23.** Text a person typed is cleaned before it is sent: no scripts or styles, and images only over `https://`.

### Records and privacy

- **Email-24.** A member can see a list of the emails that Humans sent them.
- **Email-45.** The content of an email is shown in the member's list, the admin view and the data export only if it went to an address the account has confirmed.
- **Email-25.** Sent mail is deleted after 120 days.
- **Email-46.** Mail that was not sent, or that failed, is not deleted by age.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Anyone with a valid unsubscribe link | Change that person's communication preferences |
| Anyone with a newsletter confirmation link | Confirm that signup |
| Any signed-in human, before active membership too | See their own mail history; change their own preferences |
| Any active member | Message another member; preview an email they are writing and send it to themselves (at most 5 a minute) |
| Users Admin, Board, Admin | Read another member's mail history and preferences |
| Admin | See the outbox and the template gallery; pause and resume sending; retry or discard mail; fill in missing daily counts; enter a newsletter signup |

## Negative Access Rules

- A member **cannot** see or change another member's communication preferences or mail.
- Users Admin and Board **cannot** change a member's communication preferences.
- Users Admin and Board **cannot** open the outbox.
- "Send to me" **cannot** go to any address but the signed-in human's own.
- The guest preferences page **cannot** be opened without a session or a valid link: visitors are asked to sign in.
- Pages that preview a message **cannot** put it in the outbox.
- The outbox page **cannot** show the content of an email.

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

- **Every minute**, waiting mail in the outbox is sent, ten messages at a time.
- **Urgent mail** is sent at once, without waiting for the next minute.
- **Every Sunday**, sent mail older than 120 days is deleted.
- **Deleting old mail** does not touch the daily totals per template, which are kept forever.
- **Changing a preference** takes effect on the next email.
- **"Send to me"** and **a message to a member** are audited.
- **A data export** holds the member's mail history, including mail from merged accounts, their preferences and their newsletter signups.
- **Erasing a member** deletes all their mail records, whatever their state, their preferences and their newsletter signups.
- **Merging accounts** moves the mail history and the newsletter signups to the surviving account.
- **Merging accounts** keeps the later choice for each email category.
- **Merging accounts** never changes the date on which the surviving account first opted in to a category.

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
