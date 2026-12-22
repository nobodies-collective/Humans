<!-- freshness:triggers
  src/Sections/Humans.Finance/Docs/Finance.md
  src/Sections/Humans.Finance/Docs/features/sepa-payout.md
  src/Sections/Humans.Budget/Docs/CONTEXT.md
  src/Sections/Humans.Holded/Contracts/IHoldedWrite.cs
-->
<!-- freshness:flag-on-change
  Check the coordinator handoff, supplier approval, mixed SEPA files, payment evidence and category totals.
-->

# Paying suppliers before the invoice arrives

**Proposed on 22 December 2026 · Awaiting a trial with Production and Finance**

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

**Has it been paid?** Open **My supplier payments**. You can see when Finance approves, the last four digits of the account and when the request goes into the bank file. That still means payment is unconfirmed. Humans tells you when Finance confirms the debit. Finance handles requests for bank proof.

### September · The invoice arrives

```mermaid
flowchart TD
    A["Who got the invoice?"] --> B["You"]
    A --> C["Finance"]
    B --> D["Forward it to Finance once"]
    D --> E["Finance records the invoice<br/>and checks it against the payment"]
    C --> E
    E --> F["Done · No second payment request"]
```

If Finance receives it directly, **you do nothing**. Finance owns the missing-invoice list and asks for help only when needed. Nobody has to ask for a different kind of invoice.

### Is it easier? Try it before we build

**Walkthrough result so far** · The separate practice form took **5 actions** for a repeat supplier (attach, supplier, budget, amount, send), **6** for a new name and **6** for a changed account with a budget warning. These are form actions from a simulated run. They exclude finding the file, opening the form and taps within each field. If today you simply forward the quote, that may be faster.

**Before building** · Start with a fictional PDF in the phone’s mail app. Rehearse today’s process first. Then try the practice form, including saving and selecting that PDF. Walk through Finance’s steps using sample records. No real transfers or supplier messages.

| Work to count | Today, to verify | Proposed |
|---|---|---|
| Production | Email or message the quote and chase status as needed | One request, then check the link. Forward the final invoice only if it comes to you. |
| Finance per supplier | Find approval, type transfer, enter invoice, find and match debit | Review details and approve, enter invoice with reference, link payment, verify link |
| First use or change | Check bank details | Also find or create contact if needed, enter IBAN once and record check |
| Per week | Send transfers individually alongside the reimbursement run | Review, upload and sign one file, then confirm bank matches together |
| Exceptions | Count actual calls, messages and checks | Count questions, corrected requests, missing references and ambiguous bank lines |

Both columns group Finance’s work into four tasks per supplier. Count the steps inside them, including checking the quote, contact, budget, date and account. Include file handling and switching apps.

Try a week with two suppliers and one reimbursement. Include two equal bank debits without descriptions. Ask “Has it been paid?” Then jump to September, with one invoice sent to Production and one directly to Finance.

| Trial results · pending | Today | Proposed |
|---|---|---|
| Production · active minutes, fields typed, visits and messages | — | — |
| Finance · active minutes, details retyped, bank uploads and invoice links | — | — |
| Anything confusing, missing or delegated to someone else | — | — |

**Pass if** Production can send in one visit without a separate approval message, find the payment without asking, and handle the invoice at most once. No one types a routine transfer into the bank. Compare the same week's whole run, including Finance's checks and late invoice linking. Production effort must not rise and total hands-on work must fall. If either fails, record the sticking point and change the design before signing off. Repeat with a working system before claiming time saved.

**After recording the results** · Agree / Change requested<br>
Production coordinator, date and feedback ____________________<br>
Finance reviewer, date and feedback ____________________

**Coordinators can stop here.** The rest specifies what Humans and Finance must do.

---

## Finance workflow

**Today** · [Expenses](../../../src/Sections/Humans.Expenses/Docs/Expenses.md) approves member claims and creates Holded purchases. [Finance](../../../src/Sections/Humans.Finance/Docs/Finance.md) pays member creditors by [SEPA](../../../src/Sections/Humans.Finance/Docs/features/sepa-payout.md) and reports possible supplier matches. Neither a member claim nor a [pre-approval](preapprovals.md) fits a supplier quote. It has no member claimant or purchase yet.

**First release** · Finance owns one supplier request, one budget category, one full EUR transfer and one eventual invoice. Reuse file handling and review patterns from Expenses. Extend Finance’s existing payment run and supplier reconciliation. No supplier portal, automatic inbox, mandatory document extraction, historical import, installment schedule or request for an advance invoice.

```mermaid
flowchart TD
    A["Independent Finance approval<br/>Reserve the full amount"] --> B["Weekly file with reimbursements"]
    B --> C["Confirm outgoing bank debit<br/>Show Paid"]
    C --> D["Record supplier payment in Holded<br/>Reconcile the debit"]
    A --> E["Invoice arrives in Holded<br/>Match to the request"]
    E --> F["Actual replaces commitment"]
    D --> G["Verify this payment covers this invoice"]
    F --> G
    G --> H["Close when all amounts agree"]
```

Invoice matching can precede or follow bank confirmation. The invoice never triggers another transfer.

### Request and approval

- **Production** opens a dedicated request page outside Finance. Default to the relevant budget year and next weekly run. Show eligible suppliers or accept a new name. The emailed quote, supplier, category and gross amount are enough to submit. A submitted request reserves nothing until approval.
- **Finance** reviews the original alongside the details. Find the exact Holded supplier contact and creditor account. Search for duplicates before creating a missing contact in Holded. Generate a short request reference. Record the quote reference and expected final invoice date. Suggest the last confirmed IBAN for that contact, compare to the source, enter new details once and validate the checksum. For first use or a change, record **verified via known contact** or **unverified** inline. Both allow approval. Show the requester only the last four digits once approved.
- **One Finance approver distinct from the requester** signs the exact document, payee, account, amount, requested terms and category. Compare canonical identities after merges. Finance-submitted requests require another Finance approver, including urgent cases. If none is available, show who is needed. No self-approval. Log actor, time, version, warnings and decision. Flag likely duplicates, changed details, missed dates and projected overspend. Show the projected amount over budget, recomputed at approval with earlier approvals included. Warnings allow proceeding.
- Return for correction with a reason and a link. Reject or withdraw an unpaid request without losing history. Changing approved terms invalidates approval and releases the unexecuted commitment until reapproved. Scheduling a later run alone keeps approval and shows lateness. Once exported, settle or confirm cancellation at the bank before replacement. Never rewrite a completed payment.

### One weekly file

1. Show due approved requests beside eligible reimbursements, with counts, subtotals and combined total. The treasurer reviews, downloads, uploads and signs one file at Sabadell. Preserve the member rules, cap, emails and oldest-invoice booking exclusively for members. Supplier rows use the approved snapshot and request ID, never a placeholder member, creditor balance or adjustable amount.
2. Keep the [XML builder](../../../src/Sections/Humans.Finance/Services/SepaPaymentFileBuilder.cs), schema validation and one payment block per transfer. Use a unique supplier instruction ID such as `SUP` plus 32 hex digits in all three 35-character IDs. Put the supplier’s quote reference and short request reference in the normalized 140-character remittance. Route by saved target type. An echoed reference must never send a supplier payment through member booking. Two requests for one supplier remain distinct. Test actual bank limits and signing requirements before rollout.
3. Recheck eligibility and reserve each instruction together with saving the exact file and audit evidence under serialized confirmation. A second confirmation cannot reserve it twice. Re-download on retry. Deselect invalid rows before generating a valid file. Generation never proves execution. Keep withdrawal and whole-file cancellation rules. An urgent manual transfer uses the same approval, reserves the request outside SEPA and enters the same bank review.

### Cash, invoice and exceptions

**Bank evidence.** Sabadell usually drops descriptions. Reuse exact outgoing amount, execution window, rival checks and Finance confirmation for the whole proposed match. Recheck untouched movements before writing. Retain Finance-25 for interchangeable member-only sets. A supplier and member, or two distinct supplier requests, cannot exchange payment evidence. For equal amounts, check transfer details in Sabadell and record which debit belongs to which instruction. If still unknowable, show unresolved and skip those rows. Never guess or reissue. A single aggregate debit needs the existing unique whole-file check and Finance confirmation. Retain manual handling outside the bank matching window.

**Cash first.** Save movement ID, bank date and amount before the external write. Notify Production of confirmed payment independently of posting. Use [CreateTreasuryPaymentAsync](../../../src/Sections/Humans.Holded/Contracts/IHoldedWrite.cs) as in [Store](../../../src/Sections/Humans.Store/Services/InvoiceService.cs), on the supplier and configured treasury. Save the attempt before sending and payment ID before reconciling. Reconcile by payment IDs only. Verify amount and IDs, including each part of an aggregate. Never repeat an uncertain write after a timeout, crash or unconfirmed ID. Investigate in Holded. Retry only missing reconciliation with known IDs. Posting failure never reopens payment eligibility.

**Invoice first.** If the exact approved purchase exists before posting, recheck its pending amount and payment history. With no existing payment and the full amount owed, record the confirmed debit against that purchase once instead of creating an advance. A discrepancy goes to Finance. Never use another open invoice as a substitute.

**Identifying the invoice.** Finance enters it once in Holded, optionally copying the unique request reference into the purchase description. On sync extend [Supplier reconciliation](../../../src/Sections/Humans.Finance/Services/SupplierRecon.cs). Exclude quotes, drafts, Pleo and member claims. Automatically link only a unique unused approved document matching explicit request reference, contact, gross amount, category and year. Otherwise show suggestions for Finance review, without a time cutoff. Save document ID and covered amount. Recheck corrections, reversals and removals. Mark candidates for review and covered bills as already paid when cash is confirmed on all Humans unpaid-bill lists, matching suggestions and payment review so a pending Holded link does not prompt another payment.

**Applying the advance.** [Holded’s instructions, section 4](https://help.holded.com/es/articles/10026460-conciliacion-de-facturas-pago-total-parcial-o-anticipado) describe linking an existing payment. Open that invoice for Finance with the payment reference. The [v2 specification](https://api.holded.com/openapi/api2.json) has no verified write for this link. Verify the original payment ID, invoice ID and amount by readback where available, otherwise record Finance’s evidence explicitly. A zero balance is insufficient.

Before enabling automatic posting, prove on test records that the advance can be applied later with one payment and one debit. If the API-created payment cannot be applied, use Holded’s manual payment-on-account flow and verify it. If neither works, retain the confirmed debit as unposted, show the outstanding difference and settle the actual invoice once when available. That leaves the bank line open longer. Never switch paths after a possible write without checking it first.

## What the budget shows

[Budget](../../../src/Sections/Humans.Budget/Docs/CONTEXT.md) keeps **Available = Allocated − Planned**. A **commitment** here is approved cost still outside Actual. Show **Remaining after commitments = Allocated − Actual − commitments** in Finance and authorized budget detail. Cash is informational. Never subtract planned lines or paid cash again.

| Toilets · €65,000 allocated | Actual | Commitment | Paid | Remaining after commitments |
|---|---:|---:|---:|---:|
| Approved in April | €0 | €50,000 | €0 | €15,000 |
| Bank debit confirmed | €0 | €50,000 | €50,000 | €15,000 |
| Approved September invoice matched | €50,000 | €0 | €50,000 | €15,000 |

Replace the commitment when its matched invoice contributes to Actual, even while the payment link is pending. Apply [Finance-4 to Finance-8](../../../src/Sections/Humans.Finance/Docs/Finance.md#budget-actuals) including tax, document year and single category. A possible overlap, split, wrong year or unmapped invoice makes affected combined figures unresolved until Finance verifies coverage. Keep the components visible. Never alter closed plans.

**Exceptions stay with Finance.** No automated split payments or refunds. For €60,000 approved and €20,000 actually paid, show €20,000 paid and €40,000 outstanding, keeping the €60,000 commitment before invoicing. Remove the full transfer from the queue. Resolve differences manually in Holded and record evidence. A €51,200 final cost on €50,000 paid leaves €1,200 requiring separate authorization. A €48,000 final cost leaves €2,000 to recover. A bank return is new evidence, never cancellation. Only release the residual commitment when Finance confirms the final cost or cancels an unexecuted order.

## Implementation and verification

- **Access proposal.** Confirm the Production permission with Peter before granting it. Scope to assigned requesters, their own requests and eligible categories assigned for requests, without granting budget editing. Exclude restricted and ticketing groups. Offer Finance submission for other categories. Never expose restricted figures, the member creditor directory or unrelated contacts. Limit suggestions to known suppliers excluding member contacts and accounts. Keep [Finance Manage and Board read-only](../../../src/Sections/Humans.Finance/Docs/authorization.md) on Finance pages. Enforce access on reads, actions and downloads. Restrict source documents and raw bank files to authorized handlers. Mask IBANs and keep them out of messages, audit descriptions and logs.
- **Ownership.** Finance retains versions, allocations, bank evidence and settlement links. Use the existing budget category and period, plus event ID where event-specific. Audit changes, decisions, downloads and automation. Export personal data, retain fiscal records and sever person links on erasure. Reach Holded through its contracts only. The [purchase mirror](../../../src/Sections/Humans.Holded/Contracts/HoldedPurchaseDocInfo.cs) lacks payment allocations. Obtain contract approval for any required readback and the Finance summary for Budget. Update Finance’s scope, access, member-specific payout rules and equal-debit exception, plus Budget terminology, with implementation.
- **Controls.** Add Supplier payments to Finance navigation. Show outstanding amounts by supplier, age, category, approver, expected invoice date and next action. Run [scheduled reconciliation](../../../memory/architecture/financial-reconciliation.md) nightly by period across instructions, bank movements, Holded payments and invoices. Carry open requests forward. Distinguish expected waits from overdue, missing, extra, duplicate, returned and mismatched records. Log imbalances, expose details and mark incomplete sources unavailable. Pause dependent automation. Close only with verified cash, posting, invoice and settlement.
- **Acceptance.** Test the walkthrough, denied access, self-approval, changed accounts, overrides, racing confirmations, rejected files, equal debits, mixed batches, uncertain writes, a five-month delay, differences, reversals and failed syncs. Verify unchanged member payouts, budget arithmetic and retention. Use section-owned EF migrations and tests, seeded examples, localized coordinator screens in all seven cultures, phone and desktop review and the cross-section test gate.
