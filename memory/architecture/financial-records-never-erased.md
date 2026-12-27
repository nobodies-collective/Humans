---
name: "GDPR erasure keeps financial records"
description: "GDPR erasure never deletes or anonymizes financial records (expense reports, payouts, invoices, ledger lines, bank movements). They stay whole, link to the emptied account included."
---

The section's `ErasureDeclaration` states the retention basis (copy Finance's `PayoutRetention` wording) and `EraseForUserAsync` leaves the records alone. It deletes only what is not a record, like the saved IBAN and creditor link in Finance. Never raise erasing or anonymizing such rows, as an option or a question.

**Why:** Spanish law requires the books for 6 years (Código de Comercio Art. 30) and tax records for 4 (Ley 58/2003 Art. 66); GDPR Art. 17(3)(b) allows it. A record without its counterparty is no evidence.
