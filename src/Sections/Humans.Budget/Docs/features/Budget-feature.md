<!-- freshness:triggers
  src/Sections/Humans.Budget/**
-->
<!-- freshness:flag-on-change
  Budget use cases: annual planning, department ownership, community transparency, ticketing projections and Board oversight. Functional rules live in Budget.md.
-->

# Budget use cases

Budget gives Nobodies Collective a shared financial plan: finance admins set allocations, department editors maintain their breakdowns, and humans can see where event income is intended to go.

[Budget.md](../Budget.md) owns the hierarchy, permission matrix, restricted-group visibility, amount/VAT rules and change history. The ticketing calculations are [below](#compare-ticketing-plans-with-sales). [Finance.md](../../../Humans.Finance/Docs/Finance.md) owns cash-flow reporting and accounting reconciliation.

## Plan the annual budget

As a Finance Admin or Admin, I want to create a budget year and organize its allocations and line items so the association's financial plan is visible and manageable in one place.

## Own a department's planning

As a department budget editor, I want to view department budgets and maintain the line items I may edit so I can manage my department's allocation with peer context.

## Understand where ticket money goes

As an active human, I want an accessible summary of the active budget so I can understand the association's spending priorities without seeing sensitive financial detail.

## Compare ticketing plans with sales

As a Finance Admin or Admin, I want ticket-sales actuals alongside configurable revenue and fee projections so I can assess the remaining income needed for the plan.

**Actuals.** The sync writes one revenue row per completed week (Monday to Sunday, UTC), and up to four fee rows:

- Stripe fees with known VAT, gross, at the rate that VAT implies, rounded to a whole percent between 0 and 21. The rounding can leave a few cents.
- Stripe fees known to carry no VAT, at 0%.
- Stripe fees whose VAT is unknown, at an assumed 21%.
- Platform fees, at an assumed 21%. Stripe's VAT figure says nothing about them.

A zero fee creates no row, but an existing row is updated to zero. Tax withheld by Stripe is not a budget line.

**Learned figures.** Each sync resets the average ticket price and the fee percentages from actual sales. The Stripe percentage includes fee VAT and leaves out the fixed fee per ticket, which the projection adds separately, so it is charged once.

**Projection.** The editor preview and the saved rows use the same weekly calculation:

- Weeks start on Monday, but only days between the sales start and the event date count, both included.
- A week's tickets are the daily rate times its selling days, rounded, with a minimum of one. The week in which sales start adds the initial sales.
- Fee rows use the learned percentages and an assumed 21% VAT.
- No rows are projected without both dates and a ticket price, or once the event date has passed.

**Ticket target.** The target is tickets sold plus the projected remainder. With nothing left to project, it equals tickets sold.

## Review the plan and its history

As a Board member, I want to inspect budget years, allocations, projections and recorded changes so I can oversee the financial plan without changing it.
