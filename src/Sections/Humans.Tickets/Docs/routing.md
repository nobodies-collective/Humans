<!-- freshness:triggers
  src/Sections/Humans.Tickets/Controllers/**
-->
<!-- freshness:flag-on-change
  The pages and actions of Tickets: review when a route is added, renamed or removed.
-->

# Tickets routes

Who may use them: [authorization](authorization.md).

## Buying and your own tickets: `/Tickets`

| Page | Shows |
|------|-------|
| `/Buy` | What is on sale to you, at your price. Signed out, it leads to `/Buy/Public` |
| `/Buy/Public` | What is on sale at the public price, and a form that mails a sign-in link. It never says whether the address has an account |
| `/Buy/Order/{id}` | An order you paid for or hold a ticket on |
| `/Buy/Mine` | Your tickets with QR codes, and what you can do with them |
| `/Buy/Resale/{token}` | The buy page for an invited buyer |
| `/Forecast/{id}` | An event's attendance forecast. Open to anyone with the link |
| `/Code/{token}` | The QR image the ticket email loads. Only a link Humans made works |

| Action (POST) | Does |
|---------------|------|
| `/Buy` | Starts an order and goes to the payment page |
| `/Buy/Order/{id}/Cancel` | The buyer drops an unpaid order |
| `/Buy/Mine/{ticketId}/Offer`, `/Withdraw` | Puts a ticket up for resale, or takes it back |
| `/Buy/Mine/{ticketId}/Invite`, `/CancelInvite` | Invites buyers by email, or ends the invitations |
| `/Buy/Mine/{ticketId}/Companion`, `/Companion/Withdraw` | Asks for a companion ticket, or takes the ask back |
| `/DeclareNotAttending`, `/UndoNotAttending` | You say you are not coming, or take that back |

## Reports: `/Tickets`

| Page | Shows |
|------|-------|
| `/` | Dashboard |
| `/Orders`, `/Attendees` | Lists with search and filters |
| `/Codes` | Which campaign codes were used |
| `/WhoHasntBought` | Active Volunteers with whether they hold a ticket, except who said they are not coming |
| `/SalesAggregates` | Sales by week, month, quarter, ticket type and campaign |
| `/Export/Attendees`, `/Export/Orders`, `/Export/AccountantReport`, `/Export/Donations` | CSV downloads |
| `/Admin/Contacts` | Preview of [contacts to import](features/ticket-vendor-integration.md) |
| `/Admin/Onsite` | Who is onsite |
| `/Admin/Gate` | The gate terminal's account |
| `/Participation/Backfill` | [Participation import](features/event-participation.md) |

| Action (POST) | Does |
|---------------|------|
| `/Admin/Contacts/Apply` | Imports the selected contacts |
| `/Admin/Gate/SetPassword` | Sets the gate terminal's password |
| `/Participation/Backfill` | Previews, then imports the rows |
| `/PostEventHold` | Saves the post-event hold (from `/Settings#tickets`) |

## Selling: `/Tickets/Admin`

| Page | Shows |
|------|-------|
| `/Sales`, `/Sales/Edit/{id?}` | Ticketing settings per event |
| `/Sales/Platforms` | Every payment platform and its setup |
| `/Platforms/{key}` | One platform: setup, money by state, stuck orders, unsettled refunds. Each platform's own menu row leads here |
| `/Sales/Recon` | [Reconciliation](features/checkout.md#reconciliation) |
| `/Sales/Lookup?q=` | Orders of every event by name, email, order, platform reference or ticket code |
| `/Sales/{id}/Orders`, `/Refunds`, `/Resale`, `/Companions`, `/Report` | One event's orders, refunds, resale queue, companion requests and sales report |
| `/Sales/{id}/Forecast` | The event's [attendance forecast](features/attendance-forecast.md), with the link to share |
| `/Sales/{id}/Cancel` | What cancelling the event would do, then its progress |
| `/Sales/Order/{id}` | One order with its timeline |
| `/Sales/Order/{orderId}/Ticket/{ticketId}` | One ticket |

| Action (POST) | Does |
|---------------|------|
| `/Platforms/{key}/Check` | Tests the platform's connection; changes nothing |
| `/Sales/Edit/{id?}` | Saves the settings |
| `/Sales/{id}/Forecast`, `/Forecast/Remove` | Sets the forecast's range by hand, or goes back to the calculated one |
| `/Sales/{id}/Resale/Open` | Opens or pauses resale |
| `/Sales/{id}/Resale/{offerId}/Withdraw` | Takes an offer out of the queue for its holder |
| `/Sales/{id}/Companions/{requestId}` | Approves or declines a companion request |
| `/Sales/{id}/Cancel` | Cancels the event; needs a reason and its name typed |
| `/Sales/Order/{id}/Refund`, `/Resend` | Refunds, or sends the ticket emails and receipt again |
| `/Sales/Order/{orderId}/Ticket/{ticketId}/Rename`, `/Void`, `/Companion` | The ticketing team's exceptions |
| `/Sales/Order/{orderId}/Ticket/{ticketId}/Restore`, `/OverrideRename`, `/OverrideCompanion` | Admin overrides |

`/Welcome`, where buyers land after paying on the old Ticket Tailor shop, is [Onboarding's](../../Humans.Onboarding/Docs/Onboarding.md).
