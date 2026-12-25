<!-- freshness:triggers
  src/Sections/Humans.Tickets/Controllers/TicketController.cs
  src/Sections/Humans.Tickets/Services/TicketQueryService.cs
  src/Sections/Humans.Tickets/Data/TicketRepository.cs
-->
<!-- freshness:flag-on-change
  Donor disclosure authorization, donation selection, CSV shape or export audit changed.
-->

# Accountant Donor List

Acountax needs the donations recorded through ticketing to reconcile the accountant report. Humans can distinguish a ticket's donation portion from ticket income and a separate donation, and retains the buyer context needed for that disclosure.

## Operator Journeys

- An Admin opens Sales Aggregates and downloads Ticketing Donations for the accountant.
- An order with both a VIP premium and a separate donation contributes distinct rows; paid Humans orders contribute their donation lines using the receipt reference.
- Board can inspect the export audit, while TicketsAdmin and Board roles alone cannot download this personal-data file.

## Rules

- Only an Admin can download it, because it names donors. Every download is audited with who took it, the number of donations and the total.
- Only paid orders count.
- For a Ticket Tailor order, the part of each working ticket above €315 is one donation, and a separate donation line is another.
- For an order made in Humans, each donation line is a row with its purpose, or "General" without one.
- Columns: date, order ID, name, email, type, amount. The last row is the total. Dates are Europe/Madrid.
- An erased buyer's name and email are blanked, but the amount stays.

## Related

- [Ticket delivery](ticket-delivery.md)
- [Ticket authorization](../authorization.md)
