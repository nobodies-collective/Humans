<!-- freshness:triggers
  src/Sections/Humans.Stripe/Services/StripeMirrorService.cs
  src/Sections/Humans.Stripe/Services/StripeMirrorClient.cs
  src/Sections/Humans.Stripe/Controllers/StripeController.cs
  src/Sections/Humans.Stripe/Views/Stripe/**
  src/Sections/Humans.Stripe/Jobs/StripeMirrorSyncJob.cs
-->
<!-- freshness:flag-on-change
  Mirror coverage, operator reporting journeys, search or read/sync authorization changed.
-->

# Stripe mirror

Finance operators and the Board inspect a read-only mirror of Stripe accounts before deciding what to book into Holded. It supports finding a buyer's payment, matching payouts to the bank and understanding funds held back as reserves.

## Operator Journeys

- Compare each configured account's Stripe balance with the mirrored ledger, and inspect its sync status, charges, fees, refunds, payouts and retained funds.
- Search transactions by buyer, order reference or Stripe identifier; filter by account, type or payout and open a transaction's full detail.
- Inspect automatic-payout contents and discrepancies, while recognizing that manual payouts have no linked transaction list.
- Review risk-reserve history separately from the minimum balance held around a payout.
- A Finance administrator refreshes the mirror with Sync now; Board members can read the screens without triggering a sweep.

For example, a Finance administrator starts a refresh for two accounts. One fetch fails and the other completes. The first retains its previous snapshot and the second can show new transactions. Check each account's sync status before comparing the ledger. A stale snapshot alone cannot establish a discrepancy. A Board reader can report the gap to the administrator.

## Functional Contract

The rules, roles, keys and export of personal data are in [Stripe.md](../Stripe.md).

- **Accounts** compares each account's balance (available plus pending) with the sum of the copied movements, in euros, and highlights a difference.
- **Transactions** shows the newest 1,000 matches and the full count. Search covers ids, description, buyer name and email, and metadata.
- **Payouts** flags a paid automatic payout whose movements do not add up to it. A manual payout has nothing to compare.
- **Reserves** shows the risk reserve over time. The payout minimum balance is one amount, on Accounts.
- One refresh runs at a time; a second one is skipped.

The mirror neither books into Holded nor links buyers to members.
