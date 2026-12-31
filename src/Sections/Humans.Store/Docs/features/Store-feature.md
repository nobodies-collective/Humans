<!-- freshness:triggers
  src/Sections/Humans.Store/**
  src/Sections/Humans.Stripe/Contracts/**
  src/Sections/Humans.Holded/Contracts/**
  src/Sections/Humans.Camps/Contracts/**
  src/Sections/Humans.Teams.Contracts/**
-->
<!-- freshness:flag-on-change
  Store catalog/order journeys, payment and invoice operations, reporting or implementation status changed.
-->

# 30 — Store

Camp Leads build a running tab for infrastructure and services, pay incrementally, and receive a consolidated factura. Department orders reuse the catalog to record non-billable internal demand. Orders belong to their camp season or department; acting-user IDs record provenance.

## User Stories

### US-30.1: Manage the Store Catalog (StoreAdmin)
Publish, edit or deactivate products for an event. Set pricing, deposits, VAT, ordering deadlines and accounting mappings, and inspect a product's price history. Deactivation prevents new purchases while retaining existing order history.

### US-30.2: Build a Camp's Running Tab (Camp Lead)
Open the season's order, add or remove products while permitted, maintain billing details and follow its payments and balance. Open orders follow current catalog prices; invoice issuance freezes the effective prices. Department coordinators use their separate, non-billable team-order path.

### US-30.3: Pay Online via Stripe Checkout (Camp Lead)
Pay an outstanding camp-order balance through hosted Stripe Checkout. Repeated clicks reuse the current attempt where possible; pending settlement receives feedback instead of opening another payment. Webhook processing or operator reconciliation brings Stripe's recorded outcome into the order ledger.

### US-30.4: Record Deposit Returns and Refunds (Store admin)
Credit a returned deposit against the camp order. FinanceAdmin/Admin records bank transfers and write-offs, or books a refund already sent through Stripe's dashboard, including the read-back action. Humans does not initiate Store refunds or payouts.

### US-30.5: Issue the Consolidated Factura (Treasurer)
A Store administrator finalizes an eligible camp order, issues its Holded document and follows booking/sending status. Retry a recoverable issuance or booking failure using the same order; a state requiring manual review stays visible for the operator to resolve.

### US-30.6: Treasury Sync (Background)
**Unbuilt proposal:** match Holded bank movements against outstanding bank-transfer payments and flag unmatched entries for Treasurer review. Store has no treasury-sync job or cursor. Any future implementation would read the bank-movement feed through its owning section's public interface; this story does not describe shipped automation.

### US-30.7: Admin Aggregate Summary (StoreAdmin / FinanceAdmin / Admin)
Choose an event and compare counterparty orders, product demand and the quantity cross-tab. Filter camp orders by payment status and drill into an order. Team demand remains visible without treating teams as owing payments; Board also has read access under the canonical policy.

## Functional Contract

[Store invariants](../Store.md#invariants) owns the rules on orders, pricing, payments and invoices; the detail behind the payment, invoice, booking and transfer rules is below. See also the [actors](../Store.md#actors--roles), [data model](../data-model.md) and [routes](../routing.md).

The Stripe keys and the preview webhooks are in [Stripe's architecture](../../../Humans.Stripe/Docs/Stripe.md#architecture).

### Settings

On the Store tab of `/Settings`. Both values are the accountant's call.

| Setting | Default | Meaning |
|---|---|---|
| Stripe gateway treasury | unset | The Holded payment gateway with the Store's Stripe feed (production: Stripe - Barrio Store, 44100003), picked by name from Holded's list and stored as its Holded id. While Holded can't be read it can't be changed, and a save keeps it. While unset, invoices are issued but Stripe money is not booked. |
| Simplified invoice limit | €400 | The highest order total that may be invoiced without the buyer's details. Spanish law allows €400 in general and €3,000 for retail to consumers. |

### Reports and exports

- The summary and the accounting export price Open orders at the current catalog and invoiced orders at their frozen prices, so their totals agree.
- The summary's footer adds up camps only: departments owe nothing.
- Camp invoicing, on the assistant and in Finance's to-do list, gives for each camp order the total, payments, balance and, while Open, the reason an invoice would be refused. Free text is IBAN-masked.

### Stripe payments

- Each checkout carries the order id on both the session and the payment, so a payment can be traced from the Stripe dashboard.
- A session in another currency than euro, or with none, is refused; reconciliation then reports nothing at all.
- A completed checkout is recorded as Paid when Stripe says it is paid, otherwise as Pending (SEPA and other delayed methods).
- A Pending payment becomes Paid or Failed when Stripe reports the outcome. If the outcome arrives before the completed event, the payment is recorded directly in that final state. Repeated events change nothing.
- An expired checkout removes a leftover Pending payment, never a Paid or Failed one.
- Paying the same amount again reopens the same Stripe checkout. A changed amount, or changed billing details, expires the old checkout first. If the old one was already completed, no new one opens and the camp is told a payment is pending.
- The open checkout is cleared when it completes, expires, or its missing payment is recorded.
- Reconciliation starts from every transaction on the Store's Stripe account, not from the kinds of money Humans expects. Each one is placed once: on an order, as a payout or fee, or under review. A kind Humans does not know is always under review.
- A chargeback under review is settled by recording it on the order as a refund, with Stripe's dispute id as reference.
- What is recorded here and unknown to Stripe is flagged, never removed. A payment or refund still on its way in Stripe is not a difference.
- A chargeback Stripe has given back stops the invoice booking until its record is removed from the order.
- Reconciliation reports success only if Stripe's transactions and checkouts were read and nothing is under review.

### Refunds and hand-entered payments

- The refund check reads every refund of the order's paid Stripe payments. A succeeded refund is booked as Paid, one still in progress as Pending, and a failed or cancelled one is not booked.
- A booked refund moves forward with Stripe on later checks: Pending to Paid, or Pending or Paid to Failed. It never moves back. If any payment's refunds cannot be read, nothing is booked.
- A daily job moves booked refunds the same way, and logs an error for a refund that failed and for every difference left. It records no new payment or refund: the payments page flags those, and a person records them there.
- A refund entered by hand under a Stripe refund id (`re_…`, `pyr_…`) or dispute id (`du_…`, `dp_…`) must be a refund or chargeback of this order's payments, for Stripe's amount, and takes Stripe's status. A payment id, or an id already recorded on any order, is refused. A refund that may already be on the order under another reference, or is recorded on another order, is not booked; the check says which.
- Bank transfers and refunds have no upper limit against the order, because a camp may have overpaid. Amounts are entered positive; a refund is stored negative.
- The value date becomes the payment date; without one it is the moment of entry. References hold 200 characters and notes 1000.
- Deposit returns recorded before returns named a product count as returning every deposit on their order.
- Billing details that are too long are refused, not cut: name 200, tax id 50, address 500, email 320 characters.
- The billing country is picked from a list of ISO countries, or left empty. An order still holding a code that is not one can't be invoiced until someone picks its country.

### Invoice contents

- Each product's kept deposit is what was charged less what was returned. It is one line, "<product> – kept deposit", on that product's income account.
- Returned deposits are listed in the invoice notes with amount and date.
- A write-off is a document discount percentage with four decimals, chosen so that Holded's rounding lands on the exact total. Holded rounds each line's net and VAT to cents, and takes the VAT on the net before rounding.
- If a kept deposit or a write-off cannot be matched to the cent, issuing is refused.

### Issuing and recovery

- A Holded draft books no revenue, so issuing also approves the document and reads it back. A document that is still a draft, has no number or has different totals leaves the order Open for a retry.
- One invoice is issued at a time, so two clicks can't both issue. Issuing first looks in Holded for a document tagged with the order, leaving out one a credit note cancelled in full. An approved one is adopted even if payments changed since; a draft is approved only at a zero balance with no refund pending.
- A recovered document must also match line by line on quantity, unit price and VAT rate; names may differ. One that does not match, or whose lines cannot be read, is refused and left for a person, because correcting an issued invoice takes a corrective invoice (*factura rectificativa*).
- A document this attempt just approved is not checked line by line: a wrong refusal would strand a legal invoice.

### Booking the money

Booking runs right after issuing and again on Retry.

1. Find the feed line of every payment. A Stripe charge or refund matches on its exact amount and creation second, as read from Stripe, because the feed carries no Stripe id. A line the feed missed can be added in Holded by hand: it has no time, so it matches on its amount and the Stripe id (`pi_…`, `re_…`, `pyr_…`) in its description. A bank transfer or refund matches the Holded movement id in its reference. If a line is missing, or a refund is pending, nothing is posted and the order waits.
2. Oldest first, each charge pays the invoice up to its total. Anything beyond that is booked as a collection on the camp's contact. Refunds are booked as payments to the contact. Each feed line is reconciled to what it paid.
3. Lines already reconciled and payments already on the invoice are skipped.
4. Check that the invoice owes nothing, the camp's 430 account reads 0.00 and every feed line is reconciled.

A stop before anything was posted can be retried, for example a missing setting or a `Manual` payment. A stop after posting becomes "Partly booked in Holded" and lists what was posted: collections and refund payments have no key to find them by, so a rerun could post them twice. Once it is finished there, or if Holded was right all along, **Check again** repeats step 4 only. It posts nothing: when everything agrees the order becomes Booked and the invoice is sent, otherwise it stays as it is with the reason.

### Team transfers

- One journal entry per department, product and closed month (Europe/Madrid), dated the month's last day: debit the department's account, credit the product's transfer account.
- The department's account comes from its category in the active budget year. For any other year nothing can be booked.
- Each month books the difference between the department's lines added by that month's end and what is already booked. Removed lines and price changes are therefore corrected in the next entry, with the sides swapped when the amount is negative.
- When a product's transfer account changes, the old account is reversed and the new one books the full amount.
- Store keeps no Holded ids. An entry is recognised by the key in its description, `Store transfer {year} {yyyy-MM} T{team} P{product}:`. A description that starts with `Store transfer ` but has an invalid key stops both preview and booking.
- A run starts only from the button, one at a time. It rereads the transfer accounts from Holded before and after posting, stops if Holded does not answer, and audits every post.

## Related Sections

- [Camps](../../../Humans.Camps/Docs/Camps.md)
- [Stripe](../../../Humans.Stripe/Docs/Stripe.md)
- [Finance](../../../Humans.Finance/Docs/Finance.md)
