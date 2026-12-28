<!-- freshness:triggers
  src/Sections/Humans.Tickets/Services/Delivery/**
  src/Sections/Humans.Tickets/Services/TicketsEmails.cs
  src/Sections/Humans.Tickets/Controllers/TicketCodeController.cs
  src/Sections/Humans.Tickets/Views/Tickets/Buy/Mine.cshtml
  src/Sections/Humans.Tickets/ViewComponents/IssuedTicketsViewComponent.cs
-->
<!-- freshness:flag-on-change
  Holder ticket/receipt journeys, QR delivery, delayed invitations, recovery or operator resend changed.
-->

# Ticket delivery

Each named holder needs a barcode ticket they can find at the gate. Humans emails that ticket and keeps it available in My Tickets, separately from the buyer's receipt.

## Holder, Buyer and Operator Journeys

- A named holder receives their ticket; a child without an address rides on the adult's message. Open the ticket again at `/Tickets/Buy/Mine` or in profile ticket holdings.
- The buyer receives an order-reference receipt, including for a donation-only purchase. It separates ticket VAT from donations and is labelled a receipt rather than an invoice.
- Two days later, an eligible holder receives an invitation to complete their profile and choose a shift, subject to VolunteerUpdates preferences.
- Buyers and holders receive the applicable payment-ended, resale, corrected-ticket or event-cancellation notice when their order/ticket takes that path.
- TicketsAdmin/Admin can resend a paid order with live tickets from its admin page, creating a fresh ticket/receipt send without another volunteer invitation.

## Rules

- Every ticket email shows the event, the holder, the kind of ticket, the code as text and QR, a link to My Tickets, and the rules: the ticket is named, bring photo ID, resale only through Humans. It names the payer when somebody else bought it.
- The receipt shows ticket lines with their VAT and donations without, the total and what was refunded so far. It says it is not an invoice.
- A child or companion ticket without an address travels in the adult's email, also when it is on another order.
- Tickets and receipts are system mail, so nobody can switch them off. The invitation follows the holder's VolunteerUpdates choice and goes only to a live account.
- A repeated send reuses the same delivery id and does not mail twice. A resend by the ticketing team mails again on purpose, is audited, and invites nobody a second time.
- A paid order whose tickets were never emailed is picked up again from 30 minutes to 7 days after payment. A ticket without an address is skipped, which the timeline shows.
- The holder's mail is in their own language once they have signed in, otherwise in the order's.
- The QR image in an email loads without signing in, through a protected link only Humans can make; any other link finds nothing. My Tickets shows the same image inside the page.
- There is no PDF ticket. Humans does not collect the tax ID a donation certificate would need.

## Related

- [Checkout](checkout.md)
- [Donor list](accountant-donor-list.md): uses the same receipt reference
