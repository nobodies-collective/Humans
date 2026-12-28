<!-- freshness:triggers
  src/Sections/Humans.Finance/**
  src/Sections/Humans.Finance.Contracts/**
-->
<!-- freshness:flag-on-change
  Treasurer payout review, bank upload, booking, recovery and cancellation journeys.
-->

# SEPA payout of creditor balances

Treasurers pay member creditor balances through Banco Sabadell, then account for the money in Holded. Generating a bank file does not itself settle a balance. The rules on payouts are in [Finance.md](../Finance.md#invariants). File format, matching and posting details are under [Rules](#rules). The [expense reimbursement process](../expense-reimbursement-process.md) describes the wider journey from an expense claim to settled books.

## Use Cases

### Review and generate a payout

As a FinanceAdmin or Admin, I select payable accounts on Creditors, adjust their payment amounts and the per-transfer cap, then review the proposed batch before generating it. I can make a partial payout and leave the remainder owed. Refused accounts show a reason so I can resolve the problem before trying again.

After confirmation I download the XML file and upload it through Sabadell's **Enviar ficheros**. The saved file and its transfer rows let me identify that batch later; recipients receive the payout announcement in their language. Real bank upload remains a manual operator step.

### Book transfers paid by separate bank lines

As a treasurer, I open SEPA payouts after the outgoing bank lines reach the Holded mirror. A text-matched transfer can be booked from its row; amount-and-date matches require whole-file approval through **Book file**. If the bank executed the file late, I adjust the date tolerance and review the new matches before approving them.

Booking starts in the background. I can leave the page and return to see its progress and outcome without stopping a half-posted payment. Ambiguous or unbookable matches explain why they need investigation instead of offering a booking button.

### Process a file paid by one bank line

As a treasurer, I use **Process** when Sabadell debits a whole file as one line. I review that file's candidate line before approving it, so each recipient's payment is accounted for against the shared bank debit.

### Recover a partially completed booking

As a treasurer, I inspect the booking outcome and audit trail after a Holded failure, then retry an eligible unfinished booking. The page distinguishes partial booking from a completed booking still awaiting reconciliation. When references cannot be confirmed, a journal remainder needs matching, or the transfer is too old for automatic matching, I finish the work in Holded as directed.

The scheduled sweep handles eligible text matches and reconciliation rechecks; amount-only approvals and whole-file processing remain deliberate human actions. Once a night it also re-reads older lines still open in the mirror, so a line settled in Holded leaves [Overview](reconciliation.md).

### Withdraw a bank-cancelled transfer

As a treasurer, I use **Withdraw** after the bank cancels an unexecuted transfer. The retained row records who withdrew it and when, the member receives a cancellation message, and the account becomes eligible for a replacement payout.

### Cancel a rejected file

As a treasurer, I use **Cancel file** after the bank rejects the whole file, provided none of its live transfers has progressed beyond withdrawal eligibility. I can then prepare a replacement file from Creditors. Cancellation retains the original record and sends no separate member email.

### Inspect payout records

As a Board member, I read the creditor and payout pages and audit trail to understand what was generated, booked or cancelled, without making changes.

As a recipient, I receive payout and individual-withdrawal messages and can obtain my retained payout history through the GDPR export.

## Rules

### Payout file

- The format is ISO 20022 pain.001.001.09. A file is checked against the official schema before it is saved or downloaded.
- Each transfer gets its own payment block. Sabadell ignores the "do not batch" flag inside a block and would debit several transfers as one line, which breaks matching.
- A transfer's three ids are all `<account>-NCA-<NAME>`, in capitals and at most 35 characters, so whichever one the bank echoes names the creditor account. The file's message id is `M` plus the file id.
- The payment text is `<account> - NCA - <name>`, at most 140 characters; names are at most 70. Both are reduced to the SEPA character set.
- The file carries no address, payee bank, charge or purpose code. It must never carry `SALA`, which would mark a reimbursement as payroll.
- All dates and times in the file are Madrid time.
- The cap entered on Creditors is the one enforced. `Sepa:MaxPayoutPerTransfer` (default €50) only fills the box. Amounts and cap use a decimal point; a value with a comma is refused, not read as a larger number.
- `Sepa:CreditorName`, `Sepa:CreditorIban` (overridden by `SEPA_CREDITOR_IBAN`) and `Sepa:CreditorIdentifier` are required; `Sepa:CreditorBic` is optional. Despite the names, they describe the association as payer.

### Matching a bank line

- The amount must be exact and the line untouched in Holded. The pairing is checked again when booking starts, whatever the page posted.
- Sabadell drops the payment text, so most lines match on amount and date alone, within a tolerance either side of the file date (2 days unless changed on the page).
- Two transfers for one line, two lines for one transfer, or a textless amount that is also a whole file's total go to a human.
- Equal amounts in one file pair with the same number of textless lines, provided no other line could pay any of them and every transfer in the set can be booked.
- A whole-file line must equal the total of the file's remaining transfers and be the only line that fits the only file it fits. Every transfer's creditor link is checked before any is posted.
- A pending outgoing line with no readable date could be a rival, so the sweep books nothing for two runs. From the third it skips the line, books the rest, and audits the skip once. A human fixes the line in Holded.

### Posting and recovery

- `Sepa:TreasuryAccountId` and `Sepa:TreasuryLedgerAccount` are required. Without the first, Holded would pay from its own default account.
- One booking, withdrawal or cancellation runs at a time, and a booking finishes even if the page is closed.
- Postings are dated the bank line. If they exceed what the account owes, it goes into credit and the audit entry says `OVERPAID`.
- Payment ids are saved when a booking stops part-way. A retry syncs the account first and refuses if the number of payments Holded shows for that day differs from the ids saved, or if one of those ids is unconfirmed.
- A purchase document with no known open balance also refuses the booking, unless it is a draft. Drafts are never paid.
- Holded can save a payment and still answer with an error, so an error or an unreadable answer is not proof that nothing was posted. An accepted payment without an id is kept as `unconfirmed:` for a human to check.
- The booking is saved before the bank line is reconciled. A failed reconcile leaves the booking in place, marked reconcile pending.
- Reconciling names payment ids, never documents: naming a document makes Holded create a second payment. Journal entries and unconfirmed payments cannot be named, so those lines stay pending until Holded shows them as reconciled.
- When Holded refuses more than 50 ids in one call, they are sent again in groups of 50 and the line is read back. A partly reconciled line is finished by hand in Holded.

### Limits

- A transfer from a file more than 90 days old is no longer matched to bank lines; settle it in Holded by hand.
- A transfer already booked but not yet confirmed by Holded keeps being checked, however old it is.
- A bank line shared by several transfers is not confirmed again until all of them are booked, so a retry can still finish it.
