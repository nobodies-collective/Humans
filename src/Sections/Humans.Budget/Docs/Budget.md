<!-- freshness:triggers
  src/Sections/Humans.Budget/**
  src/Sections/Humans.Budget/Contracts/**
-->
<!-- freshness:flag-on-change
  Budget lifecycle, restricted/ticketing-group rules, budget changes on Audit's temporary side, and resource-based authorization — review when Budget services/entities/controllers/auth handlers change.
-->

# Budget

## Purpose

Budget is where the association plans its money for a year: what it expects to earn, what each department may spend, and on what. Finance Admin sets the amounts, departments fill in the detail of their own part, and every human can see a summary of where the money goes.

**What good looks like.** There is one current plan, and everyone looks at the same one. A department knows what it may spend and keeps its own lines up to date. Expected ticket income follows real sales without anybody retyping it.

**Deliberate choices.** The plan is open by default: departments see each other's budgets, and only a group marked as restricted hides its detail. A closed year stays closed. Amounts are refused rather than rounded, so nobody finds a figure they did not type.

**Out of scope.** What was really spent, cash flow and paying people (Finance), claiming money back (Expenses), and selling tickets (Tickets).

## Invariants

### Access

- **Budget-1.** Anyone who is not Finance Admin or Admin changes line items only in categories linked to a team they hold Edit budget on, and never in an archived year, a restricted group or a ticketing group.
- **Budget-2.** Holding Edit budget on any team lets a person read every category that is not in a restricted or ticketing group, including other departments' and archived years'.
- **Budget-3.** A group is saved as restricted or open only when the form says which; leaving the choice out never opens a restricted group.

### Budget years

- **Budget-4.** At most one budget year is Active; activating a year closes the one that was Active.
- **Budget-5.** Nothing in a Closed year can change; the year itself can only change status or be archived.
- **Budget-6.** An Active year cannot be archived; it is closed first.
- **Budget-7.** An archived year stays Closed and its status can never change.

### Amounts

- **Budget-8.** An amount with fractions of a cent, or a fee percentage with more than four decimals, is refused, never rounded.
- **Budget-9.** A VAT rate outside 0 to 21 percent is refused.
- **Budget-10.** A form that leaves out an amount, expenditure type, VAT rate, year status or projection figure is refused; it never saves zero or a default instead.
- **Budget-11.** Cashflow-only lines never count toward income, expenses, planned or available totals.

### History

- **Budget-12.** Every change to a year, group, category or line item is in the budget history, and every edit by a person shows the full old and new values; rows generated from ticket sales get one entry per run.

### Ticketing

- **Budget-13.** Ticket sales reach only the Active year, and only from paid orders of that year's event, or of the current event when the year names none.
- **Budget-14.** The ticket sales sync and the projection never change or remove a line item someone entered by hand.
- **Budget-15.** A week whose orders were all refunded drops to zero but keeps its rows.
- **Budget-16.** If the year's event has no orders at all, the sync changes nothing.
- **Budget-17.** The projection never sells tickets before the sales start date or after the event date.
- **Budget-18.** Stripe fees whose VAT is unknown are never counted as fees without VAT.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any signed-in human | See the summary of the active year |
| Holder of the **Budget.Manage** permission ("Edit budget") on a department | See the active year's groups and categories; add, change and delete lines in categories of that department and its sub-teams |
| Board | Read every budget admin page, history included |
| FinanceAdmin, Admin | Everything: years, groups, categories, lines, restricted groups, ticket projection, ticket sales sync |

Department coordinators hold Edit budget through their role in Roles. A holding on a sub-team does not count.

## Negative Access Rules

- Humans without Edit budget **cannot** see more than the summary.
- People with Edit budget **cannot** change a year, group or category, or any line in a restricted or ticketing group.
- People with Edit budget **cannot** open a category in a restricted group or see its lines. They see the group and category names but no group subtotal or category amounts; the amounts still count in the summary.
- People with Edit budget **cannot** see ticketing groups or open a ticketing category, although its amounts count in the summary.
- Board **cannot** change anything.

## Concepts

- **Budget year**: one plan. Statuses: Draft, Active, Closed. A closed year can also be archived.
- **Group**: a part of the year, such as Departments. A **restricted group** hides its detail.
- **Category**: a part of a group with an allocated amount, usually belonging to one team. Income is positive, spending negative.
- **Line item**: one planned cost or income inside a category.
- **Cashflow-only line**: money that passes through but is not income or spending, such as a donation. It counts only in the cash flow.
- **Ticketing group**: the group whose lines Humans writes from ticket sales.
- **Projection**: the ticket sales still expected, from the figures Finance Admin sets.

## Triggers

- Every change to the budget is added to its history, which is kept for the app-wide retention period and not forever.
- Saving the projection settings rebuilds the projected lines in the same save. If the save fails, neither changes.
- Every night, ticket sales update the Active year's weekly lines and the projection is rebuilt. Finance Admin can also run this by hand. The nightly run appears in the history under its job name.
- Budget holds no personal data of its own. A person's changes reach their data export through the audit log.
- Issues filed about the budget go to FinanceAdmin and Admin.

## Architecture

**Owning services:** `BudgetService` (years, groups, categories, lines), `TicketingBudgetService` (ticket sales into the budget)
**Owned tables:** `budget_years`, `budget_groups`, `budget_categories`, `budget_line_items`, `budget_ticketing_projections`
**Caching:** none; few people use it.

| Public interface | For |
|---|---|
| `IBudgetService` | Reading years and categories (Expenses, Finance, Store, Backdoor) |
| `IBudgetDemoSeeder` | Sample budget on test hosts (Development) |

What the code does on purpose, and a change could easily break:

- **Lines generated from ticket sales are always in English.** The next sync finds last run's line by its exact text, so translating it would create a second one.
- **A failed history entry never undoes a budget change.** History is written after the save; a failure is only logged.

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- [Glossary](CONTEXT.md): the words Budget uses
- Features: [Budget use cases](features/Budget-feature.md)
