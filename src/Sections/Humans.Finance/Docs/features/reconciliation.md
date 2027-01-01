<!-- freshness:triggers
  src/Sections/Humans.Finance/Services/**
-->
<!-- freshness:flag-on-change
  How the overview, to-do list and reconciliation pages decide what to show: review when their rules or tolerances change.
-->

# Overview and reconciliation

The treasurer needs to see whether Holded, the bank, Stripe and Pleo agree, and what to do when they don't. These pages compare local copies of each; opening one never calls an outside service. The rules on money are in [Finance.md](../Finance.md#invariants).

Both pages show the association's view: plus is money in, minus is money out.

## Overview

- **The cash table** has one row per cash account: Holded says + still to book + unexplained = really there.
  - *Bank*: really there is the bank's own balance, from the newest line of Holded's bank feed. Money in it that no line Humans reads accounts for is unexplained, as one entry on the bank research page. Without a balance (none mirrored, the newest day's lines not one chain, a line of the day Holded was last read or later already reconciled, or a ledger entry on the bank account after the newest line) it is Holded's ledger plus every unreconciled feed line, of any date, whose money the ledger does not hold.
  - *Pleo*: the wallet. *Stripe*: available plus pending. A cash box, a savings account or a 441 account with no Stripe account linked has nothing to compare with and counts at Holded's figure.
- **Still to book** is money Humans can name: payouts the bank has paid, card entries and top-ups, a bank line that matches exactly one unpaid bill (a pro forma is not a bill), camp payments Store has not booked, and the reserve Stripe holds. A bank line counts once: payout, top-up, camp transfer, bill, in that order.
- A line Holded reads `forced_reconciled` is settled. A `partial` one counts for the part Holded has not reconciled. One mirrored before that part was kept, with no transfer booked here to explain it, leaves the bank row unread until the next sync.
- **Unexplained** is the rest. A source that cannot be read shows "could not be read", and so does every total resting on it, never zero.
- **Store's Stripe row** is the ledger account linked to the Stripe mirror account named `Store`. A camp order whose invoice booking needs review adds nothing to still to book: its money is unexplained, the row names it and Fix lists it.
- **Position** is cash really there, plus what others owe us, less what we owe. What the bank has paid and Holded does not hold is taken off what we owe; what an invoiced camp order has paid and Holded does not hold is taken off what is owed to us.
- **Budget against actuals** uses purchase documents. **Runway** starts from paid ticket revenue and subtracts planned spending, ignoring other income.

## To do

- Each row's name says what to do and links to the page that does it.
- One list in the order to work in: **Fix** (two records disagree), **Book** (the money has moved), **Pay**, **Tidy**, **Coming up** (including the next Modelo 303 and 111). Camps are read for this year and last.
- Book's total is Overview's still to book. Amounts are never added across sections.
- A source that cannot be read is named above the list, never shown as done; Overview's link counts them.
- A bill an unexplained bank line may have paid says so under Pay.
- Finance admins can add their own items.

## Pay

- The three steps (approve, bank file, book) and card spend are To do's own rows, from the same read.
- Every approved supplier document with something still to pay is listed; pro formas apart. A part-paid one with less than 0.05 left counts as paid.
- A bill is **paid at the bank** when the cash table claims a line for it, **may be paid** when an unexplained line fits it, and **unchecked** when the bank could not be read.
- Read only: every step is done on the page it links to.

## Breaks

- One line per check, the ones that are off first. A check is off while To do's Fix lists something for it; both come from one read.
- The checks: each compared cash account, expense reports, expense documents and supplier bills booked twice, accounts on the wrong side, camp invoice bookings, card entries changed after booking or bought twice, and our copy of Holded against its chart.
- A source that could not be read says so. Store's own payments check is only linked.
- Nothing is dismissed: a break leaves when the records agree.

## Cash forecast

- It uses the active year's budget lines and their expected dates; undated lines are totalled apart. VAT settles 45 days after the quarter ends.

## Supplier documents

- Member claims, expense bookings and Pleo purchases are left out.
- The document number opens the purchase in Holded. The account number opens the supplier's ledger in Humans. Only the document's exact contact ID can supply that account, even when similar names group documents together.
- **Possible duplicates** have the same total, the same or a similar supplier name, and dates within 90 days of each other; a pro forma matches its bill at any distance. Two bills carrying different numbers are two bills, not a double; so are two pro formas.
- **Pro formas booked as purchases** are found by words such as "presupuesto" or "proforma".
- **Unreconciled bank lines** are listed with the open documents of exactly the same amount.

## Stripe

- Each linked account is compared month by month, then payout by payout against Holded and the bank, with four days' tolerance.

## Pleo

- A wallet top-up is paired with the bank transfer of the same amount within three days.
- Entries are listed as booked, ready, or not ready with the reason.
