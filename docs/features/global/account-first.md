<!-- freshness:triggers
  src/Sections/Humans.Store/Services/InvoiceService.cs
  src/Sections/Humans.Store/Docs/features/Store-feature.md
  src/Sections/Humans.Finance/Services/FinanceCash.cs
  src/Sections/Humans.Finance/Docs/features/finance-rework.md
  src/Sections/Humans.Holded/Contracts/IHoldedWrite.cs
  docs/features/global/supplier-payments.md
-->
<!-- freshness:flag-on-change
  When money is booked to a camp's or supplier's account, how an invoice settles against it, and what the open accounts page lists.
-->

# Account first, invoice last

**Plan · 30 December 2026 · For the 2027 season. Build starts once 2026 is closed. Nothing here is built.**

> "Invoices are the last thing we do. And this goes both ways for suppliers and for camps. So money and estimates come in front, and then at the end we settle up and then send an invoice. So I don't want Marco's 7,000 payment to be sitting there for six months next year." (Peter)

> "Money came in, it goes into their account. Money leaves, it comes out of their account. As long as their account ends up to zero at the end of the day, we're done."

## The rule

Every camp and every supplier has an account in Holded from the first euro. Money is booked to that account when it moves. The invoice comes last and settles against the account. Done means the account is at zero.

## What is wrong today

In 2026 a camp's June bank transfer stayed an open bank line until its invoice in December, and some forty lines stayed open on the Stripe feed with it. A supplier paid on a pro forma stayed open the same way until its invoice came. Each was right by the rules as written:

- Store books an invoice's payments only after the invoice is issued (Store-28).
- A supplier payment ahead of its invoice "gets nothing new in Holded" ([Finance rework](../../../src/Sections/Humans.Finance/Docs/features/finance-rework.md), decision 18).

So for months the bank and Stripe rows on Overview carried money everybody could name, and a real unexplained line was hard to see among them.

## How it works

### Camps (Store)

1. **The account opens with the first payment.** Store creates the camp's contact in Holded when its first payment is booked, under the camp's name. Billing details are added to the same contact when they are filled in. Today the contact is only created at invoicing.
2. **A payment is booked when it is found in the feed.** A bank transfer Store has recorded, or a card payment, becomes money received on the camp's account, dated as the feed line, and tied to that line. A refund is money paid out of the account, tied to its line. To do lists what was found; one **Book** press books all of it (decision 7: match, then a button).
3. **The invoice settles against the account.** An order is still invoiced only at a balance of exactly zero (Store-22). After issuing, the payments on the account are moved onto the invoice, oldest first, each up to what the invoice still owes, on the same date and the same feed line. A payment that goes beyond it is replaced by two: its share on the invoice and a new one for the rest on the account, with its feed line tied to both. Refunds stay on the account. A camp that paid 120 on an order of 100 and got 20 back ends with 100 on the invoice and the account at zero.
4. **Done:** the invoice owes nothing, the camp's account reads zero, every feed line is tied. That is today's end check, unchanged.

Deposits are money in like any other; a returned deposit is money out of the account. What they mean for VAT does not change (Store-11).

### Suppliers (Finance)

1. **A payment ahead of its invoice goes to the supplier's account.** A bank line out that no bill explains gets a **Book to supplier** button: pick the supplier, and it becomes a payment on that supplier's account, tied to the line. With the [supplier queue](supplier-payments.md) the approved request already names the supplier, so it is one press. A bank debit that covers several transfers is tied in one go to all of their payments, members' and suppliers' alike, and never to part of them.
2. **Money a supplier sends back** (a deposit, a refund) is booked to the same account the same way.
3. **When the bill arrives,** and one payment on the account equals what the bill owes, the Link button (decision 6) moves that payment onto the bill. Any difference stays on the account for Finance to settle: a top-up, a refund, a credit note.
4. A pro forma is still never a bill, and the budget still counts a payment ahead of its invoice as *committed* until the invoice makes it *actual*.

### What Humans shows

- **Overview.** The bank and Stripe rows hold only what waits for a press. Nothing in the cash table's definitions changes: a feed line tied to money on an account is in *Holded says*.
- **Open accounts,** a page under Pay: every camp and supplier account that is not at zero, with the balance, since when, and what it waits for: an invoice to issue, an invoice to get, money to send back, money to collect. Never a break.
- **Position** on Overview gains two figures that open that page: *held for camps* and *paid ahead to suppliers*.
- **To do.** Under Book: camp payments found, supplier payments made ahead. Under Coming up: invoices to get from suppliers, oldest first.
- **Year end.** The checklist asks for every camp account at zero and lists the supplier accounts that are not.

## What Holded can do

| Need | Holded | State |
|---|---|---|
| A camp's contact before its invoice | Create a contact, update it later | Create is in Holded's contract here. The update there is for a supplier's name and IBAN only; a camp's billing details need their own |
| Money on an account, tied to a feed line | A payment or collection outside any document, then reconcile by its id | In use: Store books overpayments this way |
| Use that money to pay an invoice | No call applies money on account to a document. Holded's own screen can | So Humans moves it, below |
| Move it onto the invoice | Delete the payment (the feed line reads open again), pay the document, reconcile the line | Done by hand on 30 December 2026 for a supplier's bills. Humans has no call to delete a payment |

**New public surface, needs Peter's yes:** two methods on `IHoldedWrite`: delete a payment by its id, and set a contact's billing details; and one read on `IHoldedService`: Holded's payments of a date, which is how a posting is found again (below). Nothing else is new.

**Every posting can be found again.** Each payment Humans posts, on an account or on a document, names in its description the one thing it books: the Store payment, the transfer, or the bank line when there is neither; and, where a payment was replaced by two, which of the two it is. Store's department transfers are recognised the same way today. A retry looks for that key among Holded's payments of that date before it writes anything: found, it carries on from there and ties it; not found, it posts. So a posting is never made twice, and two equal transfers on one day never share a payment.

**The move is three writes, and can stop between them.** Humans stops and shows what was posted, as booking does today, and the retry above finishes it. A payment Holded took without giving its id back is found by its key; if it cannot be found, it stops for a person before any further write.

## What this replaces, when built

- **Finance rework,** decision 18, and with it the sentence that a line matching only a pro forma stays unexplained until its bill arrives.
- **Supplier payments:** "Leave the movement open in Holded"; the September step that reconciles the debit to the purchase in one call; the shared debit exception, since a supplier's part now has a payment to tie like a member's; the control that a confirmed debit "should still be pending in Holded"; the test for "zero supplier accounting writes before the invoice".
- **Store-28,** and step 1 to 3 of *Booking the money* in Store's feature spec.

Each file is corrected in the slice that changes the behaviour, not before.

## Not in this change

- **2026.** The two camp transfers still open wait for their invoices, as the rules of 2026 say.
- **Estimates and pro formas** stay out of the books.
- **Automatic booking.** Every booking is a press (decision 7).
- **A new Finance tab.** Open accounts sits under Pay.

## Build order

Each slice is its own PR and leaves things better alone.

| | Slice | Rests on |
|---|---|---|
| 1 | **Holded:** delete a payment; set a contact's billing details; read the payments of a date. Proved on one real line, read back | Peter's yes to the three |
| 2 | **Store, bank transfers:** the contact at first payment, Book on To do, the move at invoicing | 1 |
| 3 | **Store, card payments:** the same for the Stripe feed | 2 |
| 4 | **Finance:** Book to supplier, and the Link button moving money from the account | 1; Pay (slice d of the rework) |
| 5 | **Open accounts,** the two Position figures, the To do rows, the Year end lines | 2, 4 |
| 6 | **Supplier queue** books to the account when the bank match is confirmed | 4; the queue (slice k) |

## Open questions

1. **Card payments as well as bank transfers?** *Recommended:* both, the same rule, bank transfers first. *Otherwise:* bank transfers only; card payments keep waiting for the invoice.
2. **VAT on camp money received before the invoice.** As Spanish VAT law reads (Ley 37/1992, art. 75.Dos), VAT on an advance payment is due when the money is received, not when the invoice is issued. In 2026 camps paid in June and were invoiced in December. Booking to accounts makes the amounts per quarter easy to read; it does not decide what is declared. *Recommended:* Peter decides before the 2027 Store opens, and Tax forms shows money received on camp accounts per quarter either way. Refundable deposits are outside it.
3. **Which Holded account.** "Their account" is the contact's own account, where an invoice lands too, so zero means settled. Spain's chart also has separate accounts for advances. *Recommended:* the contact's own account. *Otherwise:* let the implementer decide once slice 1 shows where Holded posts.
4. **One Book press for all found camp payments, or one per order?** *Recommended:* one for all, re-reading Holded once at the end (decision 15).
