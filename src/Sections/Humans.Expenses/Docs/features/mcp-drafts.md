<!-- freshness:triggers
  src/Sections/Humans.Expenses/Mcp/*.cs
  src/Sections/Humans.Expenses/Services/IExpenseReportManagement.cs
  src/Humans.Base/Interfaces/IStagedUploads.cs
  tests/Humans.Expenses.Tests/Mcp/MyExpensesToolTests.cs
-->
<!-- freshness:flag-on-change
  Check what the draft tool can do, that it still stops at Draft and at the caller's own reports, and how a receipt reaches it.
-->

# Expense drafts through MCP

A member's connected app can prepare their expense report. The member checks it on `/Expenses` and presses Submit themselves.

## Reading

`my_expense_reports` lists the caller's own reports, newest first, with the accounts and open pre-approvals a new report can book to: what the new-report form offers. `my_expense_report` gives one report with its lines, each line's file name and size, and the page to open. Another member's report is missing, whatever the caller's roles.

## Preparing

| Action on `my_expense_draft` | Does |
|---|---|
| `create` | A new Draft for the caller, from an `account` or a `preapproval`, with an optional `subject`. |
| `edit` | Changes the account, subject or pre-approval. An empty `preapproval` drops it. An `account` is refused while a pre-approval applies, since the pre-approval sets it. |
| `add_line` | A receipt or invoice line with `description` and `amount`; `proofFor` makes it a proof row of an invoice line. `upload` stores its receipt in the same step. |
| `edit_line` | Changes a line's description or amount. |
| `remove_line` | Removes a line, with its proof rows and files. |
| `attach` | Puts an `upload` on a line, replacing the file it had. |
| `remove_file` | Removes a line's file. |

Every action but `create` needs a report that is the caller's own and in Draft. Nothing here submits, withdraws, endorses or approves, sets an IBAN, or adds a no-receipt line. Omitted fields keep their value.

The rules are the forms': the same field limits, and the same service commands, so a refusal comes back in the words the page would show. Amounts are euros with two decimals. A line has no date, supplier or currency field; an invoice in another currency goes in as its euro amount, with the original in the description.

## Receipts

A receipt arrives as a [staged upload](../../../Humans.Backdoor/Docs/features/mcp.md#send-a-file): the app gets a link from `upload_links`, sends the file, and passes the upload id. The file is then checked and stored exactly as the upload form does it (PDF, JPG, PNG or HEIC, 20 MB). A refused file stays staged; a stored one is removed from staging.

## Trail

Each write leaves an `ExpenseEditedThroughMcp` entry on the report, saying what changed. Storing or removing a file also leaves the entry the pages leave. The same edits made by the member in the browser leave none.

`MyExpensesToolTests` covers a nine-invoice draft, the own-report and Draft-only refusals for members and finance admins, that no action submits, uploads accepted and refused, and the trail.
