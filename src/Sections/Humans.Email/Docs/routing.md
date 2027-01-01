<!-- freshness:triggers
  src/Sections/Humans.Email/Controllers/**
-->
<!-- freshness:flag-on-change
  Email's routes and who may open them: review when a controller route or policy changes.
-->

# Email routes

The rules are in [Email.md](Email.md).

| Route | Who | What |
|-------|-----|------|
| `GET /Email/Outbox` | Signed in, before active membership too | Own mail history |
| `GET /Email/CommunicationPreferences` | Signed in, before active membership too | Own preferences |
| `POST /Email/CommunicationPreferences/Update` | Same | Turn one category's email on or off |
| `GET /Email/Guest/CommunicationPreferences` | Session or unsubscribe link | Preferences without a profile, or from a link |
| `POST /Email/Guest/CommunicationPreferences/Update` | Same | Change one category's email and in-app choice |
| `GET`, `POST /Email/Unsubscribe/{token}` | Anyone with the link | Goes to the guest page; an old campaign link shows a confirmation page |
| `POST /Email/Unsubscribe/OneClick` | Anyone with the link | The mail app's unsubscribe button |
| `GET`, `POST /Email/Newsletter` | Anyone, 5 signups a minute from one IP address | Sign up for the newsletter |
| `GET /Email/Newsletter/Sent` | Anyone | "Check your email", after signing up |
| `GET`, `POST /Email/Newsletter/{token}` | Anyone with the link | Confirm a newsletter signup, then the guest preferences page |
| `GET`, `POST /Email/SendMessage/{id}` | Active member | Message a member; for yourself or an opted-out member it goes back to the profile |
| `POST /Email/PreviewMarkdown` | Active member | Preview in the shared composer |
| `POST /Email/SendMarkdownToSelf` | Active member, 5 a minute | "Send to me" in the shared composer |
| `GET /Email/Admin/{id}/Outbox` | Users Admin, Board, Admin | A member's mail history; only an Admin sees the content |
| `GET /Email/EmailOutbox` | Admin | Outbox dashboard |
| `POST /Email/EmailOutbox/Pause`, `/Resume` | Admin | Pause switch, on the Settings page (`/Settings#email`) |
| `POST /Email/EmailOutbox/Retry/{id}`, `/Discard/{id}` | Admin | One failed message |
| `GET`, `POST /Email/EmailOutbox/BackfillDailyCounts` | Admin | Review, then fill in missing daily counts; never overwrites one |
| `GET /Email/EmailPreview` | Admin | Template gallery |

Sending as a team is at `/Teams/{teamId}/SendMessage/{id}`, in Teams.
