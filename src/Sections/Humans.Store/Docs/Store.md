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

The detailed payment, invoice, booking and transfer rules are in [`Store-feature.md`](features/Store-feature.md#functional-contract).

### Orders

- **Store-2.** A camp season has at most one order, and a department at most one per event.
- **Store-3.** A department's order is internal: never billed, and booked in Holded as a transfer without VAT, never as a sale.
- **Store-6.** An open order is priced at the current catalog price; issuing the invoice freezes its prices for good.

### VAT and deposits

- **Store-10.** Spanish VAT applies at the product's rate whatever the buyer's country, because all goods are handed over in Spain.
- **Store-11.** A deposit carries no VAT while it is refundable; a kept deposit is invoiced as income, 21% VAT included.

### Payments

- **Store-13.** An order's balance counts only cleared payments and refunds already sent.
- **Store-16.** Each Stripe payment and each Stripe refund is recorded once.

### Invoices

- **Store-22.** An invoice is issued only when the order's balance is exactly zero.
- **Store-23.** The invoice total is the goods plus kept deposits, less any write-off, to the cent.
- **Store-24.** An order gets one invoice.
- **Store-26.** A full invoice needs the buyer's name, address and tax id or passport number; without them only a simplified one, up to the limit in the Store settings.
- **Store-28.** An invoice's payments are booked in Holded only once each is found in the bank or Stripe feed.
- **Store-5.** An open order can change until the product's order deadline; after that only a Store admin changes it.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Camp Lead | For the camps they lead: create and see the order, change lines, edit billing details, pay online, download the invoice |
| Holder of the **Store.Manage** permission on a department | For that department: create and see its order, change lines |
| TeamsAdmin | See any order; create, change and delete department orders |
| Board | Read the store admin pages, every order, and camp invoicing in Finance and through the assistant |
| StoreAdmin | See and edit every order, catalog and settings; issue invoices; record deposit returns; record missing Stripe payments; book team transfers |
| FinanceAdmin, Admin | All StoreAdmin capabilities. Additionally: record bank transfers, refunds and write-offs, check Stripe for refunds, retry booking, resend an invoice |
| Admin | Additionally: delete a payment recorded in error |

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

None.

## Architecture

**Owning services:** `Service` (orders and payments), `CatalogService` (products and settings), `InvoiceService` (invoices and booking), `StoreTransferBooking` (team transfers)
**Owned tables:** `store_products`, `store_orders`, `store_order_lines`, `store_payments`, `store_invoices`, `store_settings`
**Caching:** none; few people use it.

| Public interface | For |
|---|---|
| `IStoreAccountingRead` | The accounting export (Backdoor); camp invoicing and unbooked camp money on Finance's overview and to-do pages |

What the code does on purpose, and a change could easily break:

- **One order table for camps and departments.** Both share the catalog, lines, access and audit. The service, not the database, checks that exactly one of the two is set.
- **One lock for Stripe money.** Checkout, webhooks, reconciliation, the refund check and order deletion share it, so two deliveries cannot record one payment twice.
- **A checkout saves only its own columns.** Saving the whole order after a round trip to Stripe would undo an edit made in the meantime.
- **A started Stripe or Holded write is never cancelled**, because nothing here could undo a half-made document.
- **The Stripe feed in Holded carries no Stripe id**, so a payment is matched on exact amount and the second it was created. A line added to Holded by hand has no time, so it must have the Stripe id in its description.
- **The accounting export goes by the order's event**, not by its camp or team: a year's export holds the events whose gates open that year. An order whose camp or team is gone still exports, because its money is in the books.
- **Holded has no test company.** A test host must never carry its key.

## Reference

- [Routes](routing.md): pages and actions
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [Store](features/Store-feature.md)
