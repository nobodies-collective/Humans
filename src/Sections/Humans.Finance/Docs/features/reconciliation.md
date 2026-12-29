<!-- freshness:triggers
  src/Sections/Humans.Finance/Services/**
-->
<!-- freshness:flag-on-change
  How the overview, to-do list and reconciliation pages decide what to show: review when their rules or tolerances change.
-->

# Overview and reconciliation

The treasurer needs to see whether Holded, the bank, Stripe and Pleo agree, and what to do when they don't. These pages compare local copies of each; opening one never calls an outside service. The rules on money are in [Finance.md](../Finance.md#invariants).

## Overview

- **Cash on hand** shows each bank and Stripe account's balance in Holded beside the balance its own source reports. A source that cannot be read shows as unknown, never as zero.
- **Net position** is cash plus what others owe us, less what we owe. It is unknown while creditor accounts cannot be read.
- **Budget against actuals** uses purchase documents. **Runway** starts from paid ticket revenue and subtracts planned spending, ignoring other income.
- **Tax calendar** shows Modelo 303 and 111 for the quarter to be filed next.

## To do before the year closes

- Every open item links to the page that settles it. A kind that cannot be read is listed as not shown, never as done.
- Finance admins can add their own items. An open one keeps the year from showing as complete.
- The chart shows the total difference between Holded and the sources, stored once a day.

## Cash forecast

- It uses the active year's budget lines and their expected dates; undated lines are totalled apart. VAT settles 45 days after the quarter ends.

## Supplier documents

- Member claims, expense bookings and Pleo purchases are left out.
- The document number opens the purchase in Holded. The account number opens the supplier's ledger in Humans. Only the document's exact contact ID can supply that account, even when similar names group documents together.
- **Possible duplicates** have the same total, the same or a similar supplier name, and dates within 90 days of each other; a quote matches at any distance.
- **Quotes booked as purchases** are found by words such as "presupuesto" or "proforma".
- **Unreconciled bank lines** are listed with the open documents of exactly the same amount.

## Stripe

- Each linked account is compared month by month, then payout by payout against Holded and the bank, with four days' tolerance.

## Pleo

- A wallet top-up is paired with the bank transfer of the same amount within three days.
- Entries are listed as booked, ready, or not ready with the reason.
