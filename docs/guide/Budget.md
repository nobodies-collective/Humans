<!-- freshness:triggers
  src/Sections/Humans.Budget/**
  src/Sections/Humans.Auth/Authorization/SystemRoleRules.cs
-->
<!-- freshness:flag-on-change
  Year/group/category/line-item structure, FinanceAdmin permissions, ticketing projection, cash flow, and audit log behavior. Review when budget views, services, entities, or EF configurations change.
-->

# Budget

## What this section is for

Budget plans and tracks money across a fiscal year — the single source of truth for budgets, plans, actuals, and audit history. Every change is recorded in the audit log, kept for one season.

The structure is four fixed levels:

```
Budget Year (named after its event)
  -> Budget Group ("Departments", "Site Infrastructure", "Admin", ...)
        -> Budget Category ("Cantina", "Sound", "Art", ...)
              -> Budget Line Item ("Food", "PA Rental", ...)
```

The budget lives on the category; line items are the plan for spending it. Positive amounts are income, negative expense. All amounts are entered **VAT/IVA-inclusive** — the gross figure actually paid or received; the VAT rate (0 / 10 / 21 %) only records the IVA portion (for projecting settlement about six weeks after the end of its quarter) and is never added on top of the amount you enter.

Only one Budget Year can be **Active** at a time. Years progress **Draft -> Active -> Closed**. Archived years are hidden from non-admin views.

![The budget page for the year: totals at the top, then each group with its categories, showing its budget, what is planned and what is still available](img/budget-year.png)

## Key pages at a glance

- `/Budget/Summary` — public summary: doughnut charts and total cards. Every authenticated human.
- `/Budget` — coordinator view: every department's budget. Open a category to see its line items, and to edit them where you have access.
- `/Budget/Admin` — consolidated budget index: accordion, summary cards, charts. FinanceAdmin and Admin; Board can read it but change nothing.
- `/Finance` — the treasurer's overview of actual money (cash, what the org owes, work to do), linking out to the budget pages. FinanceAdmin and Admin; Board can read it but change nothing.
- `/Finance/CashFlow` — weekly or monthly cash-flow projection. FinanceAdmin and Admin; Board can read it but change nothing.
- Category and line-item editors open from the accordion via **Manage Line Items**; the budget changes (filtered by year) from the year-detail toolbar's **Budget changes** button.

## As a Volunteer

### See where the money goes

Open `/Budget/Summary`. You see the Active Budget Year with Total Income / Total Expenses / Net Balance cards and **Income** and **Expenses** doughnut charts by category (absolute values; when the year projects a surplus, the expenses chart also shows Cash Reserves and Spanish Taxes slices), each backed by a breakdown table.

Line-item detail and individual ticketing line items are never exposed here. Restricted groups (e.g. salaries) and ticketing both fold into the category-level aggregates.

If you hold **Edit budget** anywhere or are a Finance Admin / Admin, a **Department Detail** link to `/Budget` appears at the top.

## As a Coordinator

(assumes Volunteer knowledge)

If you hold the **Edit budget** permission on a department (its coordinators do), you have edit rights on the line items of categories linked to that department or any team below it — nothing more.

### See your department's budget

Open `/Budget`. You see every non-ticketing group and its categories — coordinators see peer departments for context. Each category shows its budget, what is planned, what is still available (red and below zero when the plan is over), and an expenditure-type badge.

Restricted groups (typically the Admin group holding staff and meeting costs) appear with a **Restricted** badge — you can see the group name and category names, but no amounts, and cannot drill in. Ticketing groups are hidden from this view entirely; ticketing only shows up as summary aggregates in `/Budget/Summary`.

### Add, edit, and remove line items

Inside a category you can edit, use **Add Line Item** or inline edit controls. Each line item has a description, an amount entered VAT/IVA-inclusive (positive income, negative expense — enter the gross figure, do not subtract VAT), an optional expected date that feeds the cash-flow projection, a VAT rate, an optional responsible team, and optional notes.

Every edit is audit-logged. You cannot change the category's budget or CapEx / OpEx flag — those belong to FinanceAdmin. Access follows child teams: Edit budget on a department covers its sub-teams' categories too, and only a holding on a department counts.

### Track actuals against your plan

Each category shows its budget, what is planned and what is still available. Auto-generated line items (weekly ticket-sales rollups, for example) are marked **Auto** on a lighter row — don't edit those by hand; they are overwritten on the next sync.

## As a Board member / Admin (Finance Admin)

(assumes Coordinator knowledge)

Financial structure, year lifecycle, restricted groups, and the audit log live with FinanceAdmin and Admin, who alone can change them. Board can open every one of these pages read-only — including restricted groups and salaries — but edits nothing. Board approves the total; day-to-day editing is done by FinanceAdmin.

**FinanceAdmin is the app's Treasurer role.** Assignments live on the human detail page (see [Governance](Governance.md)) and are granted by Users Admin or Admin.

### Create and structure a Budget Year

From the `/Budget/Admin/Years` page use the **Create New Budget Year** form and choose the event it is for; the year takes its name from that event. On creation, a **Departments** group is auto-populated with one category per team with **Include in budget planning** on, and a **Ticketing** group is auto-created with two starter categories (**Ticket Revenue** and **Processing Fees**) plus a zero-defaulted projection row. Neither auto-created group is marked Restricted — create a Restricted group manually (typically named "Admin") if you need to keep salary and meeting lines out of coordinator and public drill-in views.

Add further groups on `/Budget/Admin/Years`, and categories from the year detail. Categories carry a CapEx / OpEx flag (default OpEx) and an optional linked team — that link drives coordinator edit rights. If you turn that setting on for a team later, use **Sync Departments** to generate a category for any such team that does not already have one in the Departments group. If you create a year without ticketing or remove the ticketing group, **Add Ticketing Group** on the year detail re-creates it.

### Lock or unlock a year

A year moves **Draft -> Active -> Closed**. Only one is Active at a time. Closing locks the year — views still work but it is read-only until you **Reactivate** it. Archived years vanish from non-admin views, can't be brought back, and stay in the budget changes filter. Years are never deleted; groups, categories and line items are.

### Configure the ticketing projection

On the Ticketing group's panel, open **Projection Parameters** to set the start date (the first day of ticket sales), the event date, initial sales count, daily sales rate, average ticket price, VAT rate, Stripe fees and the platform fee (labelled **TT Fee**). Saving rebuilds projected weekly revenue and per-week Stripe and platform fee lines through to the event date (VAT settles automatically in the cash-flow view from each line's VAT rate — it is not stored as its own line item). The ticketing sync job (`TicketingBudgetSyncJob`, daily at 04:35 cron `35 4 * * *`) materialises completed ISO weeks of actual sales into auto-generated line items and refreshes the remaining-week projections in the same pass; **Sync Actuals** on the year detail triggers it manually (Active year only). It counts only the paid orders of that year's event; a year with no event chosen counts none.

### See real spend from the accounting system

Each category on the year detail shows a **Holded** figure next to **Budget**, **Planned** and **Available** (**Vs target** for income) whenever real spend has been booked against it in the accounting system — so you can compare what was planned with what was actually invoiced; expand the category to see the Holded documents behind that figure, each linking to Holded. The figure is refreshed by a nightly pull; the Finance section's own pages, reached from its navigation, cover **Account map** (provision the accounting-side accounts), **Unmatched docs** (documents that could not be tied to a budget category), **Creditors** (per-person creditor statements) and **SEPA payouts** (payout files and their booking) for working through the gaps.

### Watch cash flow

`/Finance/CashFlow` aggregates line items by week or month and shows income, expenses, net, and cumulative net, with per-period category breakdown. Items without an expected date appear under **Unscheduled**. Restricted groups and cash-flow-only items are included — this is the solvency view, not the P&L view.

### Review the audit log

Reachable from the year-detail toolbar (**Budget changes**), filtered by Budget Year. Entries cannot be edited or deleted, even by Admin, and are kept for one season (the app-wide retention period).

## Related sections

- [Teams](Teams.md) — categories link to teams; coordinator status drives line-item edit rights.
- [Governance](Governance.md) — FinanceAdmin, Admin, and Board role assignments are managed here.
- [Admin](Admin.md) — Budget Year lifecycle and role assignment sit under admin oversight.
