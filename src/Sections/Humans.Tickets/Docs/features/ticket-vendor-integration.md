<!-- freshness:triggers
  src/Sections/Humans.Tickets/Services/AttendeeContactImportService.cs
  src/Sections/Humans.Tickets/Services/TicketVendorGateway.cs
  src/Sections/Humans.Tickets/Services/TicketQueryService.cs
  src/Sections/Humans.Tickets/Controllers/TicketController.cs
  src/Sections/Humans.Tickets/ViewComponents/MemberTicketStatusViewComponent.cs
  src/Sections/Humans.TicketTailor/**
  src/Sections/Humans.Onboarding/Controllers/WelcomeController.cs
-->
<!-- freshness:flag-on-change
  Historical ticket reporting, contact import, vendor health, discount codes, member ticket status or post-purchase routing changed.
-->

# Ticket Vendor Integration

The Ticket Tailor archive gives operators sales, attendee and accounting views, including stored Stripe fees and campaign redemptions. [Checkout](checkout.md) describes how members buy tickets through Humans.

## Operator and Member Journeys

### Inspect sales and attendees
TicketsAdmin, Board and Admin inspect the dashboard, search/filter orders and attendees (including barcodes), follow campaign-code redemptions, and drill into unmatched or unpaid records. Mutation and export rights follow their individual policies rather than the read role alone.

### Import historical attendee contacts
TicketsAdmin and Admin can preview unmatched archived attendees and select contacts to import at `/Tickets/Admin/Contacts`.

### Reconcile accounting reports
Compare weekly, quarterly and monthly views, donation/VIP splits, VAT, fees and net revenue. Inspect ticket-type face value separately from gross receipts, and use the appropriate audited accountant/donor export.

### Follow a member's ticket status
Members see their own ticket holdings and the applicable buy/non-attendance actions. A buyer who bought only for others is not treated as the holder. A post-purchase visitor to `/Welcome` follows Onboarding's sign-in/shift guidance.

## How the figures are made

- Totals count paid orders only, and working tickets on them. Pending, refunded and cancelled orders are listed but not added up. How orders made in Humans fit in: [checkout](checkout.md#reports-and-other-sections).
- A Ticket Tailor ticket above €315 is a VIP ticket. The part up to €315 is taxed, with 10% VAT included in the price; the part above is a donation without VAT.
- VAT is worked out by Humans once per order: the taxed parts, less the order's discount (never below zero), times 10/110. A discount code never lowers the donation. The vendor's own tax line is ignored.
- Net revenue is what was paid less the Stripe and Ticket Tailor fees, the VAT on Stripe's fees and any tax Stripe withheld. The last two are shown apart.
- The monthly recap for the accountant goes by month of purchase in Europe/Madrid. It is the one report that includes refunded orders: their full amount as refunded, and their fees, which nobody gives back.
- Weekly and quarterly figures are net of VAT and donations, not of fees.
- Only fees Stripe reports in euro are used; nothing is converted.
- Sales by ticket type add up listed prices, so they do not match gross revenue.

## Importing contacts

- The list is the attendees of the last imported Ticket Tailor event who have no account linked and are not erased.
- Only the rows an operator selects are imported. An address verified by one person links to them; an unknown one creates an account; one that somebody typed but never verified goes to a new account.
- An address that fits more than one person is marked ambiguous and skipped, and one on the erased list creates nothing.
- The import never changes participation, and the batch is audited.

## Related Features

- [Campaigns](../../../Humans.Campaigns/Docs/features/Campaigns-feature.md)
- [TicketTailor](../../../Humans.TicketTailor/Docs/TicketTailor.md): the connection behind the health check and discount codes
- [Event Participation](event-participation.md)
- [Accountant Donor List](accountant-donor-list.md)
