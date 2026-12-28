<!-- freshness:triggers
  src/Sections/Humans.Finance/Services/SpendingTree.cs
  src/Sections/Humans.Finance/Services/SpendingService.cs
  src/Sections/Humans.Finance/Views/Finance/Spending.cshtml
-->
<!-- freshness:flag-on-change
  What /Finance/Spending lists and how each of its measures is worked out: review when they change.
-->

# Spending

`/Finance/Spending?year=` shows where the money went against the budget: one row per expense account (group 6), in a tree. It reads local copies only.

## The tree

- Rows nest by the ` / ` path in the account's Holded name, to any depth. A name with no path goes under *Other*.
- An account is listed when it moved in the year, is mapped to the year's budget, or has a purchase, Store take or card spend of the year.
- Budget and Left are the selected year's own, active or not. An account only another year's budget maps to says
  so ("2025 budget"): every year has its own accounts under the same names.
- A budget category with no account is listed with its budget and "no account yet". Income categories are left out, account or not.
- An account row opens to its ledger lines; each line links to its entry.

## Measures

Signs are the association's: spending and budgets are negative.

| Column | Is | VAT |
|---|---|---|
| Budget | The category's allocated amount | With |
| Actual | Approved purchases dated in the year, attributed by account, then tag | With |
| Store | Team orders: minus for the buying department, plus on the product's transfer account; zero in total | Without |
| Committed | Settled card spend ready to book | With |
| Left | Actual + Store + Committed − Budget; red below zero | |
| Ledger | The account's movement in Holded, without opening, closing and result-transfer entries; its total is the income statement's expenses | Without |

- The VAT that comes back is the margin, in nobody's budget. Ledger also holds what has no purchase behind it (Store transfers, corrections), so Actual less Ledger is not that VAT.
- A group's Left is the sum of its budgeted rows: spending outside the budget does not reduce it.
- A purchase with no department is in no row; the header links to the list.

## Limits

- Budget publishes no list of years: a past year is found through the category map, so a year none of whose
  categories ever got an account has no Budget or Left.
- In such a year a team's Store take lands on the account named `Departments / <team>`.
- A source that cannot be read is named over its column, never shown as zero.
