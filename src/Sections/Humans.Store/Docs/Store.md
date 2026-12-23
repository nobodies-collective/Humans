<!-- freshness:triggers
  src/Sections/Humans.Store/**
  src/Sections/Humans.Stripe/**
  src/Humans.Base/Authorization/RoleChecks.cs
  src/Sections/Humans.Camps/Contracts/**
  src/Sections/Humans.Teams.Contracts/**
  src/Sections/Humans.Holded/Contracts/**
  src/Sections/Humans.Backdoor/Controllers/BackdoorStoreController.cs
-->
<!-- freshness:flag-on-change
  Store catalog editing, order lifecycle, OrderableUntil gate, invoice issuance idempotency, Stripe Checkout / webhook signature verification, and resource-based authorization — review when Store services/entities/controllers/auth handlers/Stripe surfaces change.
-->

# Store

## Purpose

The Store is where a barrio orders what it needs for the event, such as water, ice and tokens, from a catalog the association sets up each year. The camp lead builds one order, pays it bit by bit, and gets one invoice at the end. Departments order from the same catalog without paying.

**What good looks like.** A camp lead sees what they ordered, what they paid and what they still owe, and the figure is right. The Store admin knows how much of each thing to buy. Every euro received ends up on one invoice and in the right account in Holded.

**Deliberate choices.** An order is a running tab: prices follow the catalog until the invoice is issued, and then never move. Humans takes card payments through Stripe but never sends money back; a person does that in Stripe and records it here. When a payment or an invoice does not add up, Humans stops and shows it to a person.

**Out of scope.** Talking to Stripe (Stripe) and Holded (Holded), paying members (Finance), and the budgets departments spend from (Budget).

## Invariants

"Store admin" below means StoreAdmin, FinanceAdmin or Admin. The detailed payment, invoice, booking and transfer rules are in [`Store-feature.md`](features/Store-feature.md#functional-contract).

### Orders

- **Store-1.** An order belongs to exactly one camp season or exactly one department.
- **Store-2.** A camp season has at most one order, and a department at most one per event.
- **Store-3.** A department's order is internal and never billed: it has no billing details, no payments and no invoice, whoever asks.
- **Store-4.** A line can only be added for an active product from the catalog of the order's own event.
- **Store-5.** Lines change only while the order is Open and, except for Store admins, only through the product's order deadline (event time zone).
- **Store-6.** An Open order is priced at the current catalog price; issuing the invoice freezes price, VAT and deposit on every line for good.
- **Store-7.** A camp order goes from Open to InvoiceIssued and never back; a department's order stays Open.
- **Store-8.** A camp lead can edit billing details only while the order is Open; a Store admin can at any time.
- **Store-9.** An order can be deleted only while Open, with a zero balance, no payment of any status and no unfinished Stripe checkout.
- **Store-32.** A new camp order starts with a copy of the billing details on the camp's previous order. Later changes to one order never reach another.
- **Store-33.** Billing details on camp orders are the camp's data, not a person's. They are kept for fiscal retention (six years under the Spanish commercial code, four under tax law) and are neither cleared after a season nor erased with a member.

### VAT and deposits

- **Store-10.** Spanish VAT applies at the product's rate whatever the buyer's country, because all goods are handed over in Spain.
- **Store-11.** A deposit carries no VAT while it is refundable; a deposit the association keeps is invoiced as income with 21% VAT included in the amount.
- **Store-12.** A deposit return names its product and never exceeds the deposit still held for that product.

### Payments

- **Store-13.** The balance counts cleared payments, and refunds from the moment they are sent; incoming money still pending, and anything failed, does not count.
- **Store-14.** A camp pays online any amount up to its balance and up to Stripe's €999,999.99 per checkout, but not while an earlier payment is still settling.
- **Store-15.** An order never has two Stripe checkouts that can both be paid.
- **Store-16.** Each Stripe payment is recorded at most once, in euros, for the amount and order Stripe reports.
- **Store-17.** A Store admin can recover a paid Stripe payment that Humans missed; one that matches no camp order is shown and never recorded.
- **Store-18.** Humans never sends a refund: a person issues it in the Stripe dashboard, and FinanceAdmin or Admin then books it here, at most once per Stripe refund when read back from Stripe.
- **Store-19.** A bank transfer needs its Holded bank movement id and value date, a refund entered by hand needs a reference, and a write-off needs a reason.
- **Store-20.** Payments can be recorded before and after invoicing, but a write-off only before it and only while the camp owes money.
- **Store-21.** Prices, deposits, VAT rates and payments have at most two decimals; anything finer is refused, not rounded.

### Invoices

- **Store-22.** A new invoice is issued only at a balance of exactly zero with no refund pending.
- **Store-23.** The invoice total is the goods plus kept deposits less any write-off, to the cent; returned deposits and overpayments never become invoice lines.
- **Store-24.** An order gets one invoice: a retry after a failure completes the document already in Holded and never creates a second one.
- **Store-25.** An order becomes InvoiceIssued only with an approved, numbered Holded document whose totals match it; otherwise it stays Open.
- **Store-26.** A full invoice needs the buyer's name, address and tax id or passport number; without them only a simplified invoice is possible, up to the limit in the Store settings (€400 by default) and only if the order had no refund.
- **Store-27.** Every invoice line books to its product's own income account; a product without one, or with one missing from Holded, blocks the invoice.
- **Store-28.** Booking an invoice's money in Holded posts nothing until every payment is found in the bank or Stripe feed, and a run that stopped after posting is finished by hand, never rerun.

### Accounts and team transfers

- **Store-29.** A product can only be given an unarchived Holded account from the right range: income 7xxxxxxx, cost 6290xxxx, department transfers 6299xxxx. An account it already holds stays valid.
- **Store-30.** Department orders are booked in Holded as monthly internal transfers at the price without VAT or deposits, never as sales.
- **Store-31.** A transfer already booked is corrected by a later entry, never by back-dating, and nothing is booked while the earlier transfer entries cannot be read.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Camp Lead | For the camp seasons they lead: create and see the order, change lines, edit billing details, pay online, download the invoice |
| Holder of the **Store.Manage** permission on a department | For that department: create and see its order, change lines |
| TeamsAdmin | See any order; create, change and delete department orders |
| Board | Read the store admin pages: catalog, summary, payments, team transfers, order years |
| StoreAdmin | See and edit every order, catalog and settings; issue invoices; record deposit returns; record missing Stripe payments; book team transfers |
| FinanceAdmin, Admin | All StoreAdmin capabilities. Additionally: record bank transfers, refunds and write-offs, check Stripe for refunds, retry booking, resend an invoice |
| Admin | Additionally: delete a payment recorded in error |

## Negative Access Rules

- A camp lead **cannot** see or edit an order of a camp season they do not lead, even another season of the same camp.
- A camp lead, department holder or TeamsAdmin **cannot** change a line after the product's order deadline.
- A **Store.Manage** holding on a sub-team **cannot** be used to order.
- Camp leads and department holders **cannot** delete an order.
- TeamsAdmin **cannot** change a camp order.
- Admins **cannot** pay, bill or invoice a department order, or invoice an order twice.
- Camp leads, department holders, TeamsAdmin and Board **cannot** issue an invoice or record any payment by hand.
- StoreAdmin **cannot** record a bank transfer, refund or write-off, check Stripe for refunds, retry booking or resend an invoice.
- StoreAdmin and FinanceAdmin **cannot** delete a payment; only Admin can.
- Board **cannot** change anything, open an individual order, or read camp invoicing through the assistant.

## Concepts

- **Product**: something in one event's catalog, with a price, a VAT rate, an order deadline and sometimes a deposit.
- **Order**: the running tab of one camp season or one department. States: Open, InvoiceIssued.
- **Counterparty**: whose order it is. Its billing details are what the invoice will say.
- **Deposit**: money the camp gets back when it returns the item. A **kept deposit** is what was charged less what was returned.
- **Payment**: a row on the order for money that moved or was credited: Stripe, bank transfer, deposit return, refund or write-off.
- **Pending payment**: a bank debit the camp has authorised but Stripe has not collected yet.
- **Write-off**: a shortfall the association gives up on; it appears on the invoice as a discount.
- **Simplified invoice**: a *factura simplificada*, allowed without the buyer's details up to a legal limit.
- **Booking**: matching an invoice's payments in Holded so the camp owes nothing there.
- **Team transfer**: the monthly entry in Holded that charges a department for what it ordered.

## Triggers

- Every change to an order, its lines, payments, billing details or invoice, and every catalog or settings change, writes an audit entry. The order page shows that history, price changes included.
- When Stripe confirms, rejects or expires a payment, the order updates by itself.
- Issuing an invoice also tries to book its money in Holded.
- Once an invoice is booked, Holded emails it to the order's email, or else to the contact's. A simplified invoice without an email is not sent.
- Exporting an order's history through the Backdoor writes an audit entry, because it names members.
- Orders are not in a member's data export: they belong to a camp or department. What a member did on one is in their audit log.

## Architecture

**Owning services:** `Service` (orders and payments), `CatalogService` (products and settings), `InvoiceService` (invoices and booking), `StoreTransferBooking` (team transfers)
**Owned tables:** `store_products`, `store_orders`, `store_order_lines`, `store_payments`, `store_invoices`, `store_settings`
**Caching:** none; few people use it.

| Public interface | For |
|---|---|
| `IStoreAccountingRead` | The accounting export (Backdoor) and camp invoicing on the to-do page (Finance) |

What the code does on purpose, and a change could easily break:

- **One order table for camps and departments.** Both share the catalog, lines, access and audit. The service, not the database, checks that exactly one of the two is set.
- **One lock for Stripe money.** Checkout, webhooks, reconciliation, the refund check and order deletion share it, so two deliveries cannot record one payment twice.
- **A checkout saves only its own columns.** Saving the whole order after a round trip to Stripe would undo an edit made in the meantime.
- **A started Stripe or Holded write is never cancelled**, because nothing here could undo a half-made document.
- **The Stripe feed in Holded carries no Stripe id**, so a payment is matched on exact amount and the second it was created.
- **The accounting export goes by the order's stored year**, not by camp or event. An order whose camp or team is gone still exports, because its money is in the books.
- **Old rows without an event belong to no event.** The `store.event-ids` handover still runs at every start-up and files them under the earliest event of their year; a migration that drops `Year` or requires the event id must run after it.
- **Demo data must never reach Holded, which has no test company.** The demo story refuses to run where Holded or the Store's checkout is configured.

## Reference

- [Routes](routing.md): pages and actions
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [Store](features/Store-feature.md)
