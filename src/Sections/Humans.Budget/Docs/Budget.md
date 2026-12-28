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

- **Budget-4.** At most one budget year is Active.
- **Budget-14.** The ticket sales sync and the projection never change or remove a line somebody entered by hand.
- **Budget-20.** The budget summary counts the amounts of restricted and ticketing groups.
- **Budget-2.** Departments see each other's budgets, except the detail of restricted and ticketing groups.
- **Budget-5.** Nothing in a closed year changes.
- **Budget-13.** Ticket income in the plan comes from the real paid orders.
- **Budget-11.** Cashflow-only lines never count toward income or spending.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any signed-in human | See the summary of the active year |
| Holder of the **Budget.Manage** permission ("Edit budget") on a department | See the active year's groups and categories; add, change and delete lines in categories of that department and its sub-teams |
| Board | Read every budget admin page, history included |
| FinanceAdmin, Admin | Everything: years, groups, categories, lines, restricted groups, ticket projection, ticket sales sync |

Department coordinators hold Edit budget through their role in Roles. A holding on a sub-team does not count.

## Concepts

- **Budget year**: one plan. Statuses: Draft, Active, Closed. A closed year can also be archived.
- **Group**: a part of the year, such as Departments. A **restricted group** hides its detail.
- **Category**: a part of a group with a budget of its own, usually belonging to one team. Income is positive, spending negative.
- **Line item**: one planned cost or income inside a category.
- **Cashflow-only line**: money that passes through but is not income or spending, such as a donation. It counts only in the cash flow.
- **Ticketing group**: the group whose lines Humans writes from ticket sales.
- **Projection**: the ticket sales still expected, from the figures Finance Admin sets.

## Triggers

None.

## Architecture

**Owning services:** `BudgetService` (years, groups, categories, lines), `TicketingBudgetService` (ticket sales into the budget)
**Owned tables:** `budget_years`, `budget_groups`, `budget_categories`, `budget_line_items`, `budget_ticketing_projections`
**Caching:** none; few people use it.

| Public interface | For |
|---|---|
| `IBudgetService` | Reading years and categories (Expenses, Finance, Store, Backdoor) |

What the code does on purpose, and a change could easily break:

- **Lines generated from ticket sales are always in English.** The next sync finds last run's line by its exact text, so translating it would create a second one.
- **A failed history entry never undoes a budget change.** History is written after the save; a failure is only logged.
- **A week whose orders were all refunded keeps its rows, at zero.**
- **The ticket sales sync changes nothing while the year's event has no orders at all**, because that means sales have not opened.

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- [Glossary](CONTEXT.md): the words Budget uses
- Features: [Budget use cases](features/Budget-feature.md)
