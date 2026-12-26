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
- **Store-5.** Order lines can be changed only while the order is Open.
- **Store-34.** After a product's order deadline, counted in the event's time zone, only a Store admin can still change its order lines.
- **Store-6.** An Open order is priced at the current catalog price.
- **Store-35.** Issuing the invoice freezes the price, VAT and deposit on every order line for good.
- **Store-7.** A camp order goes from Open to InvoiceIssued and never back.
- **Store-36.** A department's order always stays Open.
- **Store-8.** A camp lead can edit an order's billing details only while the order is Open.
- **Store-37.** A Store admin can edit a camp order's billing details at any time.
- **Store-9.** An order can be deleted only while Open, with a zero balance, no payment of any status and no unfinished Stripe checkout.
- **Store-32.** A new camp order starts with a copy of the billing details on the camp's previous order.
- **Store-38.** A later change to one order never changes another order.
- **Store-33.** Billing details on a camp order belong to the camp, not to a person, and are not erased with a member.
- **Store-39.** Billing details on a camp order are kept after the season, because the law requires it (six years under the Spanish commercial code, four under tax law).

### VAT and deposits

- **Store-10.** Spanish VAT applies at the product's rate whatever the buyer's country, because all goods are handed over in Spain.
- **Store-11.** A deposit carries no VAT while it is refundable.
- **Store-40.** A deposit that the association keeps is invoiced as income, with 21% VAT included in the amount.
- **Store-12.** A deposit return is never more than the deposit still held for its product.
- **Store-41.** A deposit return can only be recorded for a named product.

### Payments

- **Store-13.** An order's balance counts cleared payments and refunds already sent, but not pending incoming payments or failed transactions.
- **Store-14.** A camp can pay online any amount up to its balance, but at most €999,999.99 per checkout, which is Stripe's limit.
- **Store-42.** A camp cannot pay online while an earlier online payment is still settling.
- **Store-15.** An order never has two Stripe checkouts that can both be paid.
- **Store-16.** Each Stripe payment is recorded at most once.
- **Store-43.** A Stripe payment is recorded in euros, for the amount and the order that Stripe reports.
- **Store-17.** A Store admin can recover a paid Stripe payment that Humans missed.
- **Store-44.** A Stripe payment that matches no camp order is shown to Store admins and never recorded.
- **Store-18.** Each Stripe refund is recorded in Humans only once.
- **Store-45.** A refund of a Stripe payment is sent by a person in Stripe, never by Humans.
- **Store-46.** Only a FinanceAdmin or Admin can read refunds from Stripe and record them in Humans.
- **Store-19.** A bank transfer can only be recorded with its Holded bank movement id and value date.
- **Store-47.** A refund entered by hand needs a reference.
- **Store-48.** A write-off needs a reason.
- **Store-20.** Payments on a camp order can be recorded both before and after its invoice is issued.
- **Store-49.** A write-off can be recorded only before the invoice is issued, and only while the camp owes money.
- **Store-21.** Prices, deposits, VAT rates and payments have at most two decimals; anything finer is refused, not rounded.

### Invoices

- **Store-22.** A new invoice is issued only at a balance of exactly zero with no refund pending.
- **Store-23.** The invoice total is the goods plus kept deposits, less any write-off, to the cent.
- **Store-50.** Returned deposits and overpayments never become invoice lines.
- **Store-24.** An order gets one invoice: a retry after a failure completes the document already in Holded and never creates a second one.
- **Store-25.** An order becomes InvoiceIssued only with an approved, numbered Holded document whose totals match it; otherwise it stays Open.
- **Store-26.** A full invoice needs the buyer's name, address and tax id or passport number.
- **Store-51.** Without the buyer's details (Store-26), an order can only get a simplified invoice, up to the limit in the Store settings (€400 by default).
- **Store-52.** An order that had a refund cannot get a simplified invoice.
- **Store-27.** Every invoice line books to its product's own income account; a product without one, or with one missing from Holded, blocks the invoice.
- **Store-28.** An invoice's payments are booked in Holded only after every one of them is found in the bank or Stripe feed.
- **Store-53.** If booking an invoice's payments in Holded breaks off halfway, a person finishes it by hand in Holded.

### Accounts and team transfers

- **Store-29.** A product can only be given an unarchived Holded account from the right range: income 7xxxxxxx, cost 6290xxxx, department transfers 6299xxxx.
- **Store-54.** A product keeps the Holded account it already has, even if that account could not be chosen for it any more.
- **Store-30.** Department orders are booked in Holded as monthly internal transfers at the price without VAT or deposits, never as sales.
- **Store-31.** A team transfer already booked in Holded is corrected by a later entry, never by back-dating.
- **Store-55.** No team transfer is booked while the earlier transfer entries cannot be read from Holded.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Camp Lead | For the camp seasons they lead: create and see the order, change lines, edit billing details, pay online, download the invoice |
| Holder of the **Store.Manage** permission on a department | For that department: create and see its order, change lines |
| TeamsAdmin | See any order; create, change and delete department orders |
| Board | Read the store admin pages, every order, and camp invoicing in Finance and through the assistant |
| StoreAdmin | See and edit every order, catalog and settings; issue invoices; record deposit returns; record missing Stripe payments; book team transfers |
| FinanceAdmin, Admin | All StoreAdmin capabilities. Additionally: record bank transfers, refunds and write-offs, check Stripe for refunds, retry booking, resend an invoice |
| Admin | Additionally: delete a payment recorded in error |

## Negative Access Rules

- A camp lead **cannot** see or edit an order of a camp season they do not lead, even another season of the same camp.
- A camp lead, department holder or TeamsAdmin **cannot** change a line after the product's order deadline.
- A **Store.Manage** holding on a sub-team **cannot** be used to order.
- Camp leads and department holders **cannot** delete an order.
- TeamsAdmin **cannot** change a camp order.
- Admins **cannot** pay, bill or invoice a department order.
- Admins **cannot** invoice an order twice.
- Camp leads, department holders, TeamsAdmin and Board **cannot** issue an invoice or record any payment by hand.
- StoreAdmin **cannot** record a bank transfer, refund or write-off, check Stripe for refunds, retry booking or resend an invoice.
- StoreAdmin and FinanceAdmin **cannot** delete a payment; only Admin can.
- Board **cannot** change anything.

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

- **Changing an order, its lines, payments, billing details or invoice, the catalog or the settings** writes an audit entry.
- **Changing an order, its lines, payments, billing details or invoice, or the price of a product on it** shows in the history on the order's page.
- When Stripe confirms, rejects or expires a payment, the order updates by itself.
- Issuing an invoice also tries to book its money in Holded.
- **Booking an invoice** makes Holded email it to the order's email address, if the order has one.
- **Booking a full invoice for an order without an email address** makes Holded email it to the contact's address.
- **Booking a simplified invoice for an order without an email address** sends no email.
- Exporting an order's history through the Backdoor writes an audit entry, because it names members.
- **A data export** holds no orders, because they belong to a camp or department.
- **A data export** says where a camp lead can see their camp's billing details.
- **What a member did on an order** is in their audit log.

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
- **The accounting export goes by the order's event**, not by its camp or team: a year's export holds the events whose gates open that year. An order whose camp or team is gone still exports, because its money is in the books.
- **Demo data must never reach Holded, which has no test company.** The demo story refuses to run where Holded or the Store's checkout is configured.

## Reference

- [Routes](routing.md): pages and actions
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [Store](features/Store-feature.md)
