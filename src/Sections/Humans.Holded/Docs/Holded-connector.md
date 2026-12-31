<!-- freshness:triggers
  src/Sections/Humans.Holded/Services/IHoldedClient.cs
  src/Sections/Humans.Holded/Contracts/Holded*.cs
  src/Sections/Humans.Holded/Services/HoldedClient.cs
  src/Sections/Humans.Holded/Services/Holded*Dto*.cs
  src/Sections/Humans.Holded/Services/HoldedClientOptions.cs
  src/Sections/Humans.Holded/Services/HoldedTransport.cs
  src/Sections/Humans.Holded/Services/HoldedJson.cs
  src/Sections/Humans.Holded/Services/HoldedCallLog.cs
  src/Humans.Base/Http/ApiClientBase.cs
-->

# Holded connector

How the Holded API v2 (`https://api.holded.com/api/v2`) behaves, and what our client does about it. The section's rules are in [Holded.md](Holded.md).

## Reading

- **A list is read to the end or the read fails.** A page without `items`, with an empty item, or with a cursor we already had fails it. A short list would delete good rows from our copy.
- **A missing id, account number, ledger amount, account total or document total fails the read.** It is never read as zero. An account or entry number with a fraction is refused, not rounded.
- **An approved purchase document must say what is still unpaid** (`payments_pending`). Without it Finance could miss an unpaid bill. On a draft it may be missing, which means unknown.
- **The chart list leaves archived accounts out**; `archived=true` lists only those. The client reads both, so an account in neither is gone.
- **A new ledger entry has `entry_number` 0** until Holded numbers it, a moment after it is posted. Its `id` is there from the start and never changes.
- **`end_date` is exclusive** for ledger entries and bank movements, so the client asks for one day more.
- **Dates come in different forms.** Ledger entries use `DD/MM/YYYY`, documents ISO. `approved_at` may have an offset; without one it is Madrid time.
- **Amounts arrive as text**, and payments and entries must send them as text.
- **A treasury account's ledger number is `accounting_account_number`**, which Holded's published API leaves out, so it may be missing. `account_number` is the bank's or gateway's own number.
- **A bank movement has no `date`.** Its date is `booking_date`, else `value_date`, taken as written and never moved to Madrid time.
- **A bank movement without a readable date is skipped and logged.** If it is pending and outgoing, the read fails instead, because it could be mistaken for a transfer Finance is matching. Finance can ask to skip a line it has already reported.
- **Notes come only when one purchase document is read**, never in the list.
- **A sales document's line `tax` is always "0"**; its rate is the key in `taxes`. The document's own `tax` is an amount. A line that cannot be read makes the document read as having no lines, because failing here would strand an invoice that is already approved.
- **A document in another currency than euros is logged**, and its amounts are read as euros.

## Writing

- **A line's `account` is the account's id, not its number.**
- **Line taxes are keys**, `s_iva_21` for sales and `p_iva_21` for purchases. The decimal point is dropped, not rounded: 7.5% is `s_iva_75`.
- **A draft sales document books nothing and has no number**, so an invoice is created, approved and read back.
- **A `sales-receipt` is a simplified invoice** (*factura simplificada*) and needs no contact; an `invoice` does.
- **Approving a document that is already approved counts as success**, so a push that is tried again does not fail.
- **There is no way to change a document or its tags.** Recategorizing is done in Holded, and our copy follows.
- **A contact `PUT` replaces the whole contact.** To change a name or IBAN the client reads the contact, changes those fields and sends everything back. `supplier_record` and `client_record` come as `{num, name}` but must be sent as the number alone. `extra_emails` must be sent inside `email`, separated by commas.
- **Holded refuses to delete a purchase document that carries a payment.**
- **Deleting a contact that is already gone counts as success** and is logged as an error, because it may mean the address is wrong.

## Payments and creations

- **Paying a document returns no payment id.** The client reads the document before and after, and takes the one new payment with the same amount, date and treasury account.
- **Holded can answer 5xx after it has saved a payment.** Only the document tells, so the client reads it again before it calls the payment failed.
- **A payment or entry accepted without a readable id gets a reference that starts with `unconfirmed:`.** Never send it again: the money is booked.
- **Another creation accepted without a readable id is a permanent error**, so nobody repeats it.

## Errors and limits

- **5xx, network errors, timeouts and 429 are temporary; other refusals are permanent.**
- **Only a read is tried again after a 429**, once, after the wait Holded asks for (60 seconds at most). A write never is.
- **`GET /usage` reports the limit where extra charges start**, not our plan's allowance.
- **The key comes only from `HOLDED_API_KEY_V2`.** Without it, as in previews, jobs do nothing.
- **An error message has IBANs masked, but `HoldedPermanentException.ResponseBody` does not.** Never log or show it.
