<!-- freshness:triggers
  src/Sections/Humans.Finance/Section.cs
  src/Sections/Humans.Finance/Controllers/FinanceController.cs
  src/Sections/Humans.Finance/Services/FinanceOverviewService.cs
  src/Sections/Humans.Finance/Services/FinanceTodo.cs
-->
<!-- freshness:flag-on-change
  The Finance tabs, what each page is for, and the definitions of break, still to book, committed and unexplained.
-->

# Finance for the finance lead

**Plan · 28 December 2026 · Being built slice by slice; each slice updates this file as it lands**

One spec from three proposals (Fable, Astra, Neon) and Peter's answers to them. It lives in Finance because every new page and service is Finance's; other sections only widen a read.

> "I think all the Legos that I want are there, and I just think that they're assembled in a poor order." (Peter)

**The design in one paragraph.** Finance gets six tabs, one per job: **Overview · To do · Pay · Spending · Breaks · Year end**. Overview says where we stand, To do says what needs him, in the order to do it. Every figure is one of three kinds and looks it: *owed* (plain), *still to book* (plain, sits in a queue), *unexplained* (red, sits in Breaks). Holded, Pleo and Stripe keep their own sidebar groups and are reached by clicking a number; no job starts there. Three pages are new (Spending, Breaks, Pay); the rest is moved, merged or relabelled.

## Peter's decisions

Binding. His words where they matter.

1. **Overview first, To do second.** "Finance, probably the overview is the first one, and then the to-do is the second tab." The difference chart goes; "dropping that table is fine".
2. **Budgets stay gross.** "More than likely we'll do things gross and then the VAT reclaim becomes a safety margin." The ledger is shown beside it, each labelled.
3. **Signs: the association's view, everywhere.** "Up means … the association got money … Minus means we spent money … that's the consistent thing across the system. I don't give a fuck what Holded does."
4. **"Breaks get fixed. They don't get closed."** No dismiss. Two alike monthly bills are two bills when each has its own invoice number; nobody types a period anywhere (decision 16).
5. **Nothing finance lives only in Humans.** "No finance data lives in humans. It's all a copy from somewhere else that's more authoritative … So, yes, we update the damn thing in Holded."
6. **Link button: yes.** A bank line that pays exactly one unpaid bill: a button records the payment in Holded and ties it to the line.
7. **No automatic booking.** "SEPA, we match, and then I have to press a button to say this matched. We never do single transfers anyway, it's always batches."
8. **Suppliers are paid by SEPA file like members,** through the queue of [supplier payments](../../../../../docs/features/global/supplier-payments.md). "It's horrible to send out money to people that we don't have accounting for in our actual Holded system."
9. **Internal Store charges count against the buying department's budget.** "If Cantina uses a power connection … they're paying for power."
10. **No typed-in bank balance.** "We get what we get from Holded. That's good enough."
11. **No new sidebar group, and no Sources tab.** "An admin section can only be the name of a section in the application." Holded, Pleo and Stripe keep their sidebar groups: "Let's just leave them the way they are … we need to simplify." (29 December)
12. **Budget is the public face.** "That is not a place where we do our setup."
13. **Camp invoices:** tab or not is this spec's call. See [Structure](#structure).

Added 29 December:

14. **A changed name or IBAN freezes that member's payouts.** "That should be like a freeze on that account. And then I have to fix it. Somebody has to fix it proactively. Otherwise … you risk paying the wrong person." Humans stops copying the change to Holded by itself; a finance admin confirms it with a button, and the press is logged. A first IBAN is not a change.
15. **Holded is re-read once, at the end of a batch.** "Don't do it after every booking. Do it at the end of a batch. So if we push a whole bunch of expenses, do a SEPA, whatever, then, once that whole thing is done, then you update it once." This is the re-read after booking. The fresh read a write or a retry makes before it posts stays. In the code the re-read is per member account. So this changes the expense push: several reports of one member in a run cost one read. A SEPA file has one transfer per account and already reads each account once; moving those reads would save nothing and leave a paid member reading as owed until the run ends, so they stay.
16. **No manual step in another system keeps Humans right.** "You can't give me manual things to do that breaks all of our tenets here."
17. **The bank's own balance is copied** ([contract 3](#contracts-for-approval)).
18. **A payment ahead of its invoice gets nothing new in Holded.** The bank line stays open there until the bill arrives and is tied to it, as [supplier payments](../../../../../docs/features/global/supplier-payments.md) says and as the ledger already shows for payments dated before their bill. *Reversed for 2027 by decision 19; it holds until that is built.*

Added 30 December:

19. **Account first, invoice last.** "Money came in, it goes into their account. Money leaves, it comes out of their account. As long as their account ends up to zero at the end of the day, we're done." For camps and suppliers alike, from the 2027 season: [the plan](../../../../../docs/features/global/account-first.md).

## Jobs

| # | Job | How often | Done when |
|---|---|---|---|
| 1 | See where we stand | Daily; before a payment | Cash, what we owe and what we are owed are on one page, nothing unexplained |
| 2 | See what needs me | Daily | To do is empty, or only waits on someone else |
| 3 | Fix a break | When one shows | The two records agree again |
| 4 | Book money that has moved | Weekly; daily at the event | Nothing is left to book |
| 5 | Approve and pay members | Weekly | File made, bank line booked, balance zero |
| 6 | Pay suppliers | Weekly; before the event on pro formas | Paid at the bank, the payment in Holded, the invoice linked when it comes |
| 7 | See where the money went | Monthly; budget reviews | Group, department, ledger line, against budget |
| 8 | Keep the map straight | Yearly; when a purchase has no department | Every category has an account, every purchase a department |
| 9 | Close a quarter or the year | Quarterly; yearly | No breaks, nothing to book, tax boxes compared, statements made |

## Words

Signs first: **plus is money in, minus is money out, from the association's side, on every page**. What we owe and what we spend are negative. *Left* on a budget is positive while there is room. Holded's own sign is never shown.

- **Check.** One comparison of two records of the same money ([`CONTEXT.md`](../../../../../CONTEXT.md)).
- **Really there.** What the keeper of the money reports: Stripe's balance, Pleo's wallet, the bank's balance as Holded's bank feed gives it.
- **Still to book.** Money that has moved, that Humans can name item by item, waiting to be booked: by a button in Humans, or in Holded where Humans has none (a top-up; a bill until the Link button ships). Never red. Every such figure is the sum of rows on To do.
- **Unexplained.** *Really there − Holded says − still to book.* Compared to the cent.
- **Break.** A check with an unexplained difference: two records disagree and nothing waiting in Humans says why. A break is never closed by hand; it leaves the list when the records agree.
- **Committed.** Approved cost that Holded does not hold yet, counted against its budget: card spend ready to book, and (with the supplier queue) a payment approved ahead of its invoice.
- **Could not be read.** A source that did not answer. Shown as that, never as zero and never as fine.

**Never a break:** camp payments not invoiced, card entries waiting for a category or a receipt, payouts the bank has paid that wait for the button, a bank line that matches exactly one bill, unpaid bills and members owed, purchases with no department.

### The cash table

One row per cash account, on Overview only.

| Column | Is |
|---|---|
| Holded says | The account's balance in Holded's ledger |
| Still to book | The named items of this account, each cell linking to them |
| Unexplained | The rest. The only red cell; links to the account's research page. The bank's cell also counts the lines nobody has explained, so two that cancel still show |
| Really there | Holded says + still to book + unexplained |

| Account | Really there comes from | Still to book holds |
|---|---|---|
| Bank | Holded's bank feed: the ledger plus every feed line whose money is not in the ledger yet. (The feed also carries the bank's own balance; Humans does not copy it today. See [contract 3](#contracts-for-approval).) | Payout transfers the bank has paid; lines that match exactly one unpaid bill; top-ups; camp transfers Store has recorded |
| Pleo | Pleo's wallet balance | Settled card entries not booked; top-ups not booked |
| Stripe, each account | Stripe's available plus pending | Camp card payments Store has not booked; the reserve Stripe holds |
| Cash box, savings | Nothing to compare with: counted at Holded's figure and marked so | |

A feed line whose payment is already in the ledger and only waits to be reconciled counts as nothing: its money is in *Holded says*.

**A bank line is counted once.** It belongs to the first queue that claims it, in this order: payout transfer, top-up, camp transfer, bill. Store naming the line beats a bill that only has its amount. A line a payout transfer claims is never offered to a bill, and gets no Link button. A bill two lines could each have paid is claimed by neither: both lines stay unexplained. A pro forma is never a bill: a line that matches only a pro forma is a payment ahead of its invoice (decision 18), gets no Link button, and stays unexplained, with the pro forma named, until its bill arrives and is tied to it.

**What we owe** gets the same treatment in the Position card: Holded's figure less what is already paid and waiting to be booked, so a payout the bank has paid is not counted against cash and again as debt.

### Spending measures

One row per expense account, grouped by the path in its name (`Departments / La Cantina`). An account with no path goes under *Other*, so the tree's total is the income statement's.

| Column | Is | From |
|---|---|---|
| Budget | The category's amount, with VAT | Budget, joined through Finance's account map |
| Actual | Approved purchases, with VAT, dated in the year | Holded's purchase documents (Finance-4, Finance-7) |
| Store | What the department took from the Store, without VAT; plus for the service that sold it. Zero in total | Store's team orders |
| Committed | See above | Finance's card booking; later the supplier queue |
| Left | What is used taken off the budget. With the signs above: Actual + Store + Committed − Budget. A budget of −1,000 with −100 spent leaves 900. Red below zero | |
| Ledger | What the account holds in Holded for the year, without reclaimable VAT | Holded's ledger |

Budget, Actual and Left are with VAT; Ledger is without, and the page says so. The VAT that comes back is the margin, in nobody's budget. Ledger also differs from Actual by what is posted with no purchase behind it (Store transfers, corrections), so the page never calls the gap between the two VAT. An account outside the map shows its Ledger and "not in the budget". A row opens to its ledger lines, and each line to its entry.

## Structure

```
Finance
  Overview    /Finance             cash table, position            → Cash forecast
  To do       /Finance/ToDo        Fix, Book, Pay, Tidy, Coming up
  Pay         /Finance/Pay         approve → bank file → book; supplier bills; card spend
                                   → Creditors, statement, SEPA review, SEPA payouts, Card spend
  Spending    /Finance/Spending    the tree                        → Account map, Purchases with no department
  Breaks      /Finance/Breaks      every check, off ones first     → the research pages
  Year end    /Finance/YearEnd     the checklist                   → Statements, Tax forms
```

**To do's order** is the order to work in: a break can mean a bill is about to be paid twice, so fixing comes before paying more.

1. **Fix**: two records disagree. The open breaks.
2. **Book**: the money has moved, Holded does not know yet. Its total is Overview's *still to book*.
3. **Pay**: people are waiting. Approve, pay members, pay suppliers.
4. **Tidy**: no money moves. Purchases with no department, department Store transfers.
5. **Coming up**: nothing to do yet. Tax dates.

A source that could not be read is named above all five. Each row is a name that opens the page that does the job, what is waiting, and one amount. No button per row. Amounts are never added across sections.

**Every page, and what becomes of it:**

| Page | Becomes |
|---|---|
| `/Finance` | **Overview.** Keeps cash and position. Work tiles go to To do, budget against actuals to Spending, runway to Cash forecast, income to Statements, tax calendar to To do |
| `/Finance/ToDo` | **To do.** The ordered list. The chart, its nightly job and its table retire. The cash table moves to Overview. The year view moves to Year end |
| `/Finance/CashFlow` | Keep, under Overview |
| `/Finance/Creditors`, `/{account}` | Keep, under Pay |
| `/Finance/Sepa`, review | Keep, under Pay. No booking without a button |
| `/Finance/Pleo` | Keep, under Pay, named **Card spend** |
| `/Finance/SupplierRecon`, `StripeRecon`, `ExpenseRecon`, `HoldedDuplicates` | Keep, as research pages under Breaks. Unpaid bills are listed on Pay |
| `/Finance/HoldedAccounts` | Keep, under Spending, as **Account map** |
| `/Finance/HoldedUnmatched` | Keep, under Spending, as **Purchases with no department** |
| `/Finance/Statements`, `TaxForms` | Keep, under Year end |
| `/Holded/*`, `/Pleo/*`, `/Stripe/*` | Keep, with their sidebar groups (decision 11). Reached from every number that names them |
| `/Expenses/Review` | Keep in Expenses. Step 1 of Pay |
| `/Store`, order, `/Store/Admin/*` | Keep in Store. To do's camp row opens Store's list on the orders to invoice |
| `/Budget/*` | Untouched, but for one link: on the finance admin's year page each category opens its row on Spending |
| `/Settings#finance` | Keep |

- **Camp invoices are not a Finance tab.** The page is Store's, Store admins work it too, and one To do row plus the Stripe cell on Overview reach it. A tab would put a page Finance does not own in Finance's strip.
- **No Set-up tab.** Account map and unmatched purchases sit under Spending, where their effect shows; card categories stay a Pleo page; department transfers stay in Store.
- **Three wrong links go:** "Back to Finance" on Creditors, Account map and Unmatched docs opens Budget today.

## Contracts for approval

New public surface needs Peter's yes. Nothing else in this plan adds any. Contract 1 landed with Overview. Contract 2 (a Base menu property for a Sources tab) is dropped with that tab.

| # | Where | Change | Needed by | Why not what exists |
|---|---|---|---|---|
| 3 | Holded, bank movement. **Approved 29 December** | Pass through the balance the bank reports after each line (new nullable column, Holded migration) | An independent bank figure | Today the bank's *really there* is worked out from the feed lines; it cannot catch a line the feed never delivered. Two read calls to Holded first, to see that Sabadell fills it in |
| 4 | Store, `IStoreAccountingRead`. **Open** ([question 3](#open-questions)) | The result of Store's own payments check (how many payments are off) | Breaks' count | Until then Breaks lists that check as "on its own page" |

Spending needs none: a past year's budget is found through Finance's account map and the reads Budget already publishes.

Changes to Finance's own rules, in the slice that makes them:

- [Finance.md](../Finance.md) says Finance writes to Holded's books only to book a payout or a Pleo entry. The Link button (decision 6) adds a third.
- Finance-24 goes with the SEPA thread's PR (decision 7).

## What Holded can hold

Checked against Holded's published API and what was observed before; nothing was written to Holded.

| Need | Holded | So |
|---|---|---|
| Record a payment on a bill and tie it to a bank line | Both calls exist and are in use (payouts, Store) | The two calls need no new contract. If the second fails, the payment stands untied: the next press ties that payment (Holded lists a bill's payments), never records a second |
| A note on a bill that exists | No call writes a note, a tag or a field to an existing purchase. Replacing the purchase re-posts its entry. The only additive write is an attachment | Not needed: decision 4 |
| A home for a payment made before its invoice | A payment on account on the supplier, reconciled to the bank line: both calls exist. Tying it to the invoice later is a step in Holded's own screen; the API has none. Purchase orders need Holded's Inventory module and cannot be paid or reconciled by API | Not needed: decision 18 |
| The bank's balance | In the bank feed; not copied today | Contract 3 |

## Build order

Each slice is its own PR off main and leaves Finance better alone.

| | Slice | Rests on |
|---|---|---|
| a | **Overview and To do.** Landed, with the table's drop | |
| b | **Spending.** Landed | |
| c | **Breaks.** Landed. The list of checks and one shared header on the research pages: the sum, then what is unexplained. The pages keep every row they list today. Alike bills by invoice number (decision 4) | Nothing new; contract 4 widens it |
| d | **Pay.** The pipeline page with the full list of unpaid bills, then the Link button | Decision 6 |
| e | **The bank row's two gaps.** Landed. A payout booking stopped half-way is counted once; a line Store names is never taken for a top-up | Nothing new |
| f | **The freeze** on a changed name or IBAN | Decision 14 |
| g | **One re-read per batch.** Landed | Decision 15 |
| h | **Tabs.** Six tabs, pages under their tabs, the three links, Card spend's name | Nothing new |
| i | **Year end.** The checklist | c |
| j | **The bank's own balance** | Contract 3 |
| k | **Supplier queue,** as its spec says | Question 1 |

Already moving elsewhere, built on and not repeated: the sweep's automatic booking is being removed in its own thread, which keeps the per-row Book button as the tool for a file the bank paid in part.

## Open questions

1. **A supplier's bill that arrives after its payment.** The supplier spec has Humans tie the earlier bank line to the bill by itself when exactly one bill fits the approved request. Decision 7 says match, then a button. *Recommended:* a button; the pair waits on To do under Book.
2. **The "Manual items" card on To do** holds reminders that live only in Humans (decision 5). *Recommended:* no new ones: the form goes now. The card shows while it holds an open reminder, and each can still be ticked. Once none is open the card goes, and the table is dropped in its own PR with Peter's yes.
3. **Store's Stripe check on Breaks** ([contract 4](#contracts-for-approval)). *Recommended:* Store publishes its count. *Otherwise:* Breaks links to Store's page with no count.
