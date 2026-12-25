---
name: "GDPR erasure keeps financial records"
description: "GDPR erasure never deletes or anonymizes financial records (payouts, invoices, ledger lines, bank movements); retain them as fiscal records and only sever the person link."
---

The section's `ErasureDeclaration` states the retention basis (copy Finance's `PayoutRetention` wording) and `EraseForUserAsync` drops only the link to the person. Never raise erasing or anonymizing such rows, as an option or a question.

**Why:** Spanish law requires the books for 6 years (Código de Comercio Art. 30) and tax records for 4 (Ley 58/2003 Art. 66); GDPR Art. 17(3)(b) allows it. A record without its counterparty is no evidence.
