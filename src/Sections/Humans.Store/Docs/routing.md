<!-- freshness:triggers
  src/Sections/Humans.Store/Controllers/**
-->
<!-- freshness:flag-on-change
  The Store pages and actions: review when a Store controller changes.
-->

# Store routes

Who may use them: [authorization](authorization.md).

| Page | Shows |
|---|---|
| `/Store` | The orders you may see, one row each, with create and delete. If your camp or department has the only order you may see, it opens that order, which then shows the catalog too |
| `/Store/Order/{id}` | One order: lines, totals, payments, invoice, billing details, history |
| `/Store/Order/{id}/Invoice` | The invoice PDF, read live from Holded |
| `/Store/Admin/Catalog?eventSettingsId=` | Products of one event |
| `/Store/Admin/Catalog/Edit/{id?}` | Add or edit a product, with its price history |
| `/Store/Admin/Catalog/Accounts?eventSettingsId=` | The Holded accounts of every product of an event |
| `/Store/Admin/Summary?eventSettingsId=` | Totals by camp and department, by product, and both crossed |
| `/Store/Admin/Payments` | Every transaction on the Store's Stripe account against the recorded ones |
| `/Store/Admin/Transfers?year=` | Department orders still to book in Holded |

| Action (POST) | Does |
|---|---|
| `/Store/Order/Create/{campSeasonId}` | Creates a camp's order |
| `/Store/Team/{teamId}/Create` | Creates a department's order |
| `/Store/Order/{id}/AddLine`, `/RemoveLine` | Changes the lines |
| `/Store/Order/{id}/UpdateCounterparty` | Saves the billing details |
| `/Store/Order/{id}/Pay` | Opens the Stripe checkout |
| `/Store/Order/{id}/Delete` | Deletes the order |
| `/Store/Order/{id}/RecordPayment` | Records a bank transfer, deposit return, refund or write-off |
| `/Store/Order/{id}/Payment/{paymentId}/Delete` | Deletes a payment row |
| `/Store/Order/{id}/CheckStripeRefunds` | Books refunds made in the Stripe dashboard |
| `/Store/Order/{id}/IssueInvoice` | Issues the invoice, or finishes one that stopped halfway |
| `/Store/Order/{id}/BookInvoice` | Retries booking the invoice's money; after a stop that posted, only checks Holded again |
| `/Store/Order/{id}/ResendInvoice` | Has Holded email the invoice again |
| `/Store/Admin/Catalog/Save`, `/Catalog/Deactivate/{id}`, `/Catalog/Accounts` | Changes products |
| `/Store/Admin/Payments/RecordMissing` | Records every paid checkout Humans missed |
| `/Store/Admin/Payments/CheckRefunds` | Books or updates every Stripe refund Humans is behind on |
| `/Store/Admin/Transfers/Book` | Posts the team transfers that are ready |
| `/Store/Admin/Settings` | Saves the Store tab of `/Settings` |
| `/Store/StripeWebhook` | Anonymous, signed by Stripe |

Assistant tool: `store_camps`, read only.
