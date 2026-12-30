<!-- freshness:triggers
  src/Sections/Humans.Finance/Docs/Finance.md
  src/Sections/Humans.Finance/Docs/features/sepa-payout.md
  src/Sections/Humans.Budget/Docs/CONTEXT.md
  src/Sections/Humans.Holded/Contracts/IHoldedService.cs
  src/Sections/Humans.Holded/Contracts/IHoldedWrite.cs
-->
<!-- freshness:flag-on-change
  Check the coordinator handoff, supplier approval, mixed SEPA files, payment evidence and category totals.
-->

# Paying suppliers before the invoice arrives

**Proposal · Updated 23 December 2026 · Awaiting a trial with Production and Finance**

## For production coordinators

**Can you request payment in one visit to Humans?** Imagine the toilet supplier emails a €50,000 quote in April, needs payment next week and sends the invoice in September. The quote is the pro forma. The example below is fictional.

### April · Ask for payment

```mermaid
flowchart TD
    A["1 · Open Request supplier payment<br/>Attach the emailed quote"] --> B["2 · Fill in one form<br/>Supplier, budget and total<br/>Change date or flag new bank details if needed"]
    B --> C["3 · Send to Finance"]
    C --> D["Finance signs off and pays<br/>Humans shows you the status"]
```

**What you fill in** · Choose the supplier and budget, enter the total including tax and change “next weekly payment” if needed. If the supplier is new, type the name. If you have different bank details, flag them. Finance can take the IBAN (bank account number) from the attachment. No bank or accounting setup to finish before sending.

> **Example request**<br>
> Toilet hire · PF-24.pdf<br>
> **Example Sanitation** · **€50,000** · **Site infrastructure / Toilets**<br>
> Pay in the next weekly run · Last paid account ends in 1234<br>
> **Send to Finance**

**Send once.** No separate approval message. A budget warning lets you continue. If Finance has a question, you get a link with your answers still there.

**Has it been paid?** Open **My supplier payments** to see approval, the last four account digits and payment status. **In bank file** means payment is still unconfirmed. Humans tells you **Paid** once the bank debit is matched and shows whether the invoice is still missing. Finance handles requests for bank proof.

### September · The invoice arrives

```mermaid
flowchart TD
    A["Who got the invoice?"] --> B["You"]
    A --> C["Finance"]
    B --> D["Forward it to Finance once"]
    D --> E["Finance enters the invoice once in Holded<br/>Humans automatically matches it to the bank debit"]
    C --> E
    E --> F["Done · No second payment request"]
```

If Finance receives it directly, **you do nothing**. Finance follows up on missing invoices and handles any differences. The supplier sends their usual invoice.

### Is it easier? Try it before we build

**Count the work.** Attach the quote, select the supplier, choose the budget, enter the amount and send. Those five form actions exclude opening the form and finding the attachment. A new supplier name or a change flag adds one action. Include those when comparing with forwarding an email.

| Work to count | Today, to verify | Proposed |
|---|---|---|
| Production | Email or message the quote and chase status as needed | One request, then check the link. Forward the final invoice only if it comes to you. |
| Finance per supplier | Find approval, type transfer, enter invoice, find and match debit | Review and approve the request, then enter the invoice once in Holded |
| First use or change | Check bank details | Also find or create contact if needed, enter IBAN once and record check |
| Per week | Send transfers individually alongside the reimbursement run | Review, upload and sign one file, then confirm bank matches together |
| Exceptions | Count actual calls, messages and checks | Count questions, corrections and matches that need Finance review |

Rehearse the same week both ways with fictional documents. Start in the phone’s mail app. Include finding the file, switching apps, checking bank details and confirming the weekly run with two suppliers and a reimbursement. Ask “Has it been paid?” Then jump to September, with one invoice sent to Production and one directly to Finance. For a matching invoice, Finance should be done as soon as it is entered in Holded.

| Trial results · pending | Today | Proposed |
|---|---|---|
| Production · active minutes, fields typed, visits and messages | — | — |
| Finance · active minutes, details retyped, bank uploads and manual matches | — | — |
| Anything confusing, missing or delegated to someone else | — | — |

**Pass if** Production can send in one visit without a separate approval message, find the payment without asking, and handle the invoice at most once. No one types a routine transfer into the bank. Compare the same week's whole run, including Finance's checks and any exceptions. Production effort must not rise and total hands-on work must fall. If either fails, record the sticking point and change the design before signing off. Repeat with a working system before claiming time saved.

**After recording the results** · Agree / Change requested<br>
Production coordinator, date and feedback ____________________<br>
Finance reviewer, date and feedback ____________________

**Coordinators can stop here.** The rest specifies what Humans and Finance must do.

---

## Finance workflow

**Today** · [Expenses](../../../src/Sections/Humans.Expenses/Docs/Expenses.md) approves member claims and creates Holded purchases. [Finance](../../../src/Sections/Humans.Finance/Docs/Finance.md) pays member creditors by [SEPA](../../../src/Sections/Humans.Finance/Docs/features/sepa-payout.md) and reports possible supplier matches. Neither a member claim nor a [pre-approval](preapprovals.md) fits a supplier quote. It has no member claimant or purchase yet.

**First release** · Finance owns one supplier request, one budget category, one full EUR transfer and one eventual invoice. Reuse file handling and review patterns from Expenses. Extend Finance’s existing payment run and supplier reconciliation. No supplier portal, automatic inbox, mandatory document extraction, historical import, installment schedule or request for an advance invoice.

**Changing for 2027.** [Account first, invoice last](account-first.md) books the debit to the supplier's account when it is confirmed, where this spec leaves it open in Holded until the invoice. Until that is built, the text below stands.

**The bank supplies the payment evidence.** Sabadell sends the outgoing movement to Holded. Humans reads it from Holded. Until the invoice arrives, the debit stays unreconciled in Holded and the approved cost stays visible against its budget in Humans.

```mermaid
flowchart TD
    A["Finance approves the request<br/>Reserve the full amount"] --> B["Weekly SEPA file<br/>Suppliers and reimbursements"]
    B --> C["Sabadell executes the transfer"]
    C --> D["Holded imports the bank debit"]
    D --> E["Humans matches the debit to the transfer<br/>Paid · awaiting invoice"]
    E --> F["Finance enters the final invoice in Holded"]
    F --> G["Humans matches the invoice to the request<br/>Actual replaces the commitment"]
    G --> H["Humans automatically reconciles the debit<br/>directly with the invoice in Holded"]
```

This shows the usual order. If the invoice arrives first, match it to the request and wait for the bank debit. Neither a file download nor an invoice proves payment.

### Request and approval

- **Production** uses **My supplier payments → Request payment**. Finance owns this requester view separately from its admin pages. Default to the relevant budget year and next weekly run. Show eligible suppliers or accept a new name. The emailed quote, supplier, category and gross amount are enough to submit. A submitted request reserves nothing until approval.
- **Finance** reviews the original alongside the details. Find the existing Holded contact or create it once as a [supplier](../../../src/Sections/Humans.Holded/Contracts/HoldedContactDtos.cs). If the creditor account number is missing, show **Awaiting account number** and refresh the contact before export. Keep the rest of the run available. Record the expected final invoice date. Suggest the last confirmed IBAN for that contact, compare to the source, enter new details once and validate the checksum. For first use or a change, record **verified via known contact** or **unverified** inline. Both allow approval. Show the requester only the last four digits once approved.
- **One Finance approver distinct from the requester** signs the exact document, payee, account, amount, requested terms and category. Compare canonical identities after merges. Finance-submitted requests require another Finance approver, including urgent cases. If none is available, show who is needed. No self-approval. Log actor, time, version, warnings and decision. Flag likely duplicates, changed details, missed dates and projected overspend. Show the projected amount over budget, recomputed at approval with earlier approvals included. Warnings allow proceeding.
- Return for correction with a reason and a link. Reject or withdraw an unpaid request without losing history. Changing approved terms invalidates approval and releases the unexecuted commitment until reapproved. Scheduling a later run alone keeps approval and shows lateness. Once exported, settle or confirm cancellation at the bank before replacement. Never rewrite a completed payment.

### One weekly file

1. Show due approved requests beside eligible reimbursements, with counts, subtotals and a combined total. The supplier request authorizes its exact amount and destination. Member eligibility, limits and notifications stay as they are.
2. Both supply the same transfer details to the [existing SEPA builder](../../../src/Sections/Humans.Finance/Services/SepaPaymentFileBuilder.cs) — creditor account number, recipient name, IBAN and amount. Keep the existing IDs, remittance text, one transfer per account, one payment block per transfer and schema checks. Humans links the transfer to the request internally. No extra supplier reference. If two requests share an account, Finance picks one and the other stays queued.
3. Recheck eligibility and reserve each payment as the file is saved. Concurrent confirmations cannot include a request twice. The treasurer uploads and signs one file at Sabadell. Re-download that file on retry. Keep existing cancellation and withdrawal rules. An urgent manual transfer requires the same approval and reserves the request outside SEPA.

### April · Confirm payment in Humans

Use the [existing bank matching rules](../../../src/Sections/Humans.Finance/Docs/features/sepa-payout.md#matching-a-bank-line) for every account. Humans only proposes matches; Finance confirms them, normally together. Keep the existing rules for equal amounts and whole files.

For supplier transfers the scheduled sweep, **Book file** and **Process** all use the approved request in place of a member binding. Save the confirmed movement ID, treasury, bank date and amount against the transfer in Humans. While awaiting the invoice, show **Paid · awaiting invoice**, notify the requester and keep the commitment. **Leave the movement open in Holded.** No payment, journal entry or reconciliation is posted for the quote.

**Paid in Humans and booked in Holded are separate facts.** A matched supplier row is complete for the run. Exclude it and its debit from rematching, file retries and payout selection. Member reimbursements post immediately. Their separate bank lines reconcile as usual.

**Shared debit exception.** If a debit covers several transfers including a supplier, post any member payments immediately and keep their IDs. Leave the shared debit pending for Finance to reconcile as a whole when the invoices arrive. Neither the file action nor the scheduled sweep may reconcile just the member portion or apply the full debit to one purchase.

### September · Reconcile the original debit

**Find the invoice.** Finance enters the final invoice once in Holded. On sync, extend [supplier reconciliation](../../../src/Sections/Humans.Finance/Services/SupplierRecon.cs) to match one unused approved purchase to one open request for the same supplier contact, gross amount, category and budget year. Exclude quotes, drafts, Pleo and member claims. Accept only a unique match in both directions. No reference to copy and no invoice age cutoff. Send competing candidates and differences to Finance.

**Check the amounts.** Immediately before the call, [refresh the purchase and bank feed](../../../src/Sections/Humans.Holded/Contracts/IHoldedService.cs). Look up the original debit by ID in the saved treasury on the saved date. Require one pending, unshared debit whose absolute amount equals both the approved invoice total and its current outstanding balance. Skip the write if the refresh fails or the balance is unknown.

**Reconcile automatically in one call.** Pass the treasury and movement IDs to [ReconcileBankMovementAsync](../../../src/Sections/Humans.Holded/Contracts/IHoldedWrite.cs) with one [Holded purchase reference](https://api.holded.com/openapi/api2.json). The example uses a fictional purchase ID.

```json
{
  "documents": [
    { "document_type": "purchase", "document_id": "0123456789abcdef01234567" }
  ]
}
```

Holded records the payment as part of reconciliation. Humans sends no payment date, creates no separate payment and requests no further approval. The 90-day window applies only to finding the bank debit. A September invoice for an April debit follows the same automatic path.

**Existing payments.** Holded applies the entire bank line to a purchase. Where a payment already exists, keep the [payment-ID rule](../../../src/Sections/Humans.Holded/Contracts/HoldedTreasuryDtos.cs) to avoid creating a duplicate. At implementation, narrow the contract comments and [SEPA booking guidance](../../../src/Sections/Humans.Finance/Docs/features/sepa-payout.md#posting-and-recovery) accordingly. The existing document reference accepts `purchase`. Adding a public `HoldedReconcileDocumentType.Purchase` constant needs Peter’s approval.

**Verify the result.** Record the movement and purchase IDs before the call. Keep purchase references out of the [SEPA sweep’s automatic retries](../../../src/Sections/Humans.Finance/Services/Service.cs). After a lost response, refresh both sides. Close a confirmed match without another write. Retry only if the previous attempt is confirmed unapplied and the same checks still pass. Surface a refusal with its reason to Finance, without resubmitting on each sync. Keep partial, conflicting or uncertain results open for investigation. A zero balance alone cannot identify the payment. A confirmed debit stays paid in Humans throughout. Never queue another transfer.

If no debit was matched within 90 days, Finance can link the actual bank line manually or confirm non-execution before withdrawal. The commitment stays until covered by the invoice or the order is cancelled.

## What the budget shows

[Budget](../../../src/Sections/Humans.Budget/Docs/CONTEXT.md) keeps **Available = Budget − Planned**. A **commitment** here is approved cost still outside Actual. Show **Remaining after commitments = Budget − Actual − commitments** in Finance and authorized budget detail. Cash is informational. Never subtract planned lines or paid cash again.

| Toilets · €65,000 budget | Actual | Commitment | Paid | Remaining after commitments |
|---|---:|---:|---:|---:|
| Approved in April | €0 | €50,000 | €0 | €15,000 |
| Bank debit confirmed | €0 | €50,000 | €50,000 | €15,000 |
| Approved September invoice matched | €50,000 | €0 | €50,000 | €15,000 |

Replace the commitment when its matched invoice contributes to Actual, even while bank reconciliation is pending. Apply [Finance-4](../../../src/Sections/Humans.Finance/Docs/Finance.md#invariants) including tax, document year and single category. A possible overlap, split, wrong year or unmapped invoice makes affected combined figures unresolved until Finance verifies coverage. Keep the components visible. Never alter closed plans.

**Exceptions stay with Finance.** No automated split payments or refunds. If a manual transfer covers only €20,000 of an approved €60,000, show €20,000 paid and €40,000 outstanding, keeping the €60,000 commitment before invoicing. Remove the full transfer from the queue. Resolve differences manually in Holded and record evidence. A €51,200 final cost on €50,000 paid leaves €1,200 requiring separate authorization. A €48,000 final cost leaves €2,000 to recover. A bank return is new evidence, never cancellation. Only release the residual commitment when Finance confirms the final cost or cancels an unexecuted order.

## Implementation and verification

- **Access proposal.** Confirm the Production permission with Peter before granting it. Scope to assigned requesters, their own requests and eligible categories assigned for requests, without granting budget editing. Exclude restricted and ticketing groups. Offer Finance submission for other categories. Never expose restricted figures, the member creditor directory or unrelated contacts. Limit suggestions to known suppliers excluding member contacts and accounts. Keep [Finance Manage and Board read-only](../../../src/Sections/Humans.Finance/Docs/authorization.md) on Finance pages. Enforce access on reads, actions and downloads. Restrict source documents and raw bank files to authorized handlers. Mask IBANs and keep them out of messages, audit descriptions and logs.
- **Ownership.** Finance retains versions, allocations, bank evidence and settlement links. Keep the budget category and period. For an event purchase use the event’s ID to distinguish events in the same year. Audit changes, decisions, downloads and automation. Export personal data, retain fiscal records and sever person links on erasure. Reach Holded through its contracts only. The [purchase mirror](../../../src/Sections/Humans.Holded/Contracts/HoldedPurchaseDocInfo.cs) lacks payment allocations. Obtain contract approval for any required readback and the Finance summary for Budget. Update Finance’s scope, access, member-specific eligibility and booking rules, plus Budget terminology, with implementation.
- **Controls.** Add Supplier payments to Finance navigation. Show outstanding amounts by supplier, age, category, approver, expected invoice date and next action. Run [scheduled reconciliation](../../../memory/architecture/financial-reconciliation.md) nightly by period across instructions, bank movements, Holded payments and invoices. Compare counts and totals, carrying open requests forward. A confirmed debit awaiting its invoice should still be pending in Holded. Flag it if it disappears or changes status. Include open items in the [year-end review](../../../src/Sections/Humans.Finance/Docs/features/reconciliation.md#to-do-before-the-year-closes). Show overdue invoices separately from missing, extra, duplicate, returned and mismatched records. Log imbalances, expose details and mark incomplete sources unavailable. Pause dependent automation. Close only when the original debit and the invoice reconcile.
- **Acceptance.** Test the walkthrough, denied access, self-approval, changed accounts, overrides, racing confirmations, rejected files, mixed batches, uncertain writes, differences, reversals and failed syncs. For an April debit and September invoice, assert zero supplier accounting writes before the invoice, one automatic reconciliation by purchase ID, no separate payment call, no date argument and no manual step. Replaying a sync must create no duplicate. Also test invoice first, a shared debit, a changed or unknown balance, an existing payment, refusal and a lost response. Verify an outstanding supplier invoice cannot hold up an unrelated reimbursement in the same file. Check budget arithmetic and retention. Use section-owned EF migrations and tests, seeded examples, localized coordinator screens in all seven cultures, phone and desktop review and the cross-section test gate.
