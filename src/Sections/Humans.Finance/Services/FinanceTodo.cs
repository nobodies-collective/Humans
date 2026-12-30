using System.Globalization;
using Humans.Base.Extensions;
using Humans.Expenses.Contracts;
using Humans.Finance.Contracts;
using Humans.Finance.Models;
using Humans.Store.Contracts;
using NodaTime;

namespace Humans.Finance.Services;

/// <summary>
/// To do's rows. Pure over the pages' own reads, so a test seeds it directly. Amounts are from the association's side
/// (plus is money in) and never add up across sections. A source that could not be read is named, never shown as done.
/// </summary>
internal static class FinanceTodo
{
    private const string PleoUrl = "/Finance/Pleo";
    private const string StoreUrl = "/Store";
    private const string CreditorsUrl = "/Finance/Creditors";
    private const string SupplierReconUrl = "/Finance/SupplierRecon";
    private const string SepaUrl = "/Finance/Sepa";
    private const string DocsUnread = "Holded's purchase documents have not been mirrored yet";

    internal static (List<FinanceTodoRow> Rows, List<string> NotShown, List<FinanceCheck> Checks) Build(
        FinanceTodoSources s)
    {
        var rows = new List<FinanceTodoRow>();
        var notShown = new List<string>();
        var checks = new List<FinanceCheck>();
        // Every Fix row comes through a check, so To do and Breaks hold the same ones.
        void Check(string name, string records, string url, string? unread, IEnumerable<FinanceTodoRow> found,
            FinanceCashRow? cash = null)
        {
            var mine = found.ToList();
            checks.Add(new FinanceCheck(name, records, url, unread, mine, cash));
            rows.AddRange(mine);
        }
        void NotShown(string what, string why) => notShown.Add($"{what}: {why.TrimEnd('.')}.");

        if (s.Cash is null) NotShown("Cash accounts", "The Holded ledger mirror has never synced");
        foreach (var row in s.Cash?.Rows ?? [])
            if (row.Unknown is { } why) NotShown(row.Name, why);
        if (s.Suppliers.DocsSyncedAt is null)
            NotShown("Supplier bills", DocsUnread);
        if (s.CreditorsUnavailable is { } creditors) NotShown("Creditor accounts", creditors);
        if (!s.Expenses.IsAvailable) NotShown("Expense check", s.Expenses.UnavailableReason!);

        var noLedger = s.Cash is null ? "The Holded ledger mirror has never synced" : null;
        var noDocs = s.Suppliers.DocsSyncedAt is null ? DocsUnread : null;
        var noPleo = noLedger ?? (s.Pleo.Wallet is null ? "Pleo has not been swept yet" : null);

        if (noLedger is not null) Check("Cash accounts against Holded", "Each account's keeper and the ledger", "/Finance", noLedger, []);
        foreach (var account in s.Cash?.Rows.Where(r => r.Kind != FinanceCashKind.Uncompared) ?? [])
            Check($"{account.Name} against Holded", account.Kind switch
            {
                FinanceCashKind.Bank => "Holded's ledger and its bank feed",
                FinanceCashKind.Pleo => "Holded's ledger and Pleo's wallet",
                _ => "Holded's ledger and Stripe's balance",
            }, account.ResearchUrl, account.Unknown, AccountRows(new FinanceCashTable([account])), account);

        var expenses = ExpensesCheck(s.Expenses);
        checks.Add(expenses);
        rows.AddRange(expenses.Rows);

        var creditorRows = s.CreditorsUnavailable is null ? CreditorRows(s.Creditors).ToList() : [];
        Check("Expense documents booked twice", "Expense lines and Holded's documents", "/Finance/HoldedDuplicates",
            s.CreditorsUnavailable ?? noDocs, creditorRows.Where(r => r.Kind == FinanceTodoKind.DoubledExpenses));
        Check("Accounts on the wrong side", "Supplier and member accounts in Holded", CreditorsUrl,
            s.CreditorsUnavailable ?? noLedger,
            creditorRows.Where(r => r.Kind is FinanceTodoKind.SuppliersInDebit or FinanceTodoKind.MembersOweUs));
        rows.AddRange(creditorRows.Where(r => r.Kind == FinanceTodoKind.MembersWeOwe));

        var bills = BillsCheck(SupplierRecon.Duplicates(s.Suppliers.Docs, null), s.Suppliers.DocsSyncedAt);
        checks.Add(bills);
        rows.AddRange(bills.Rows);
        var campRows = CampRows(s.Camps).ToList();
        Check("Camp invoice bookings", "Store's invoices and Holded", StoreUrl, null,
            campRows.Where(r => r.Kind == FinanceTodoKind.BookingNeedsReview));
        rows.AddRange(campRows.Where(r => r.Kind != FinanceTodoKind.BookingNeedsReview));

        Check("Card entries changed after booking", "Pleo and Holded's books", PleoUrl, noPleo, ChangedCardRows(s.Pleo.View));
        Check("Card purchases booked twice", "Pleo and Holded's purchases", PleoUrl, noPleo, DoubledCardRows(s.Pleo.View));
        Check("Our copy of Holded against Holded", "The mirrored lines and Holded's chart",
            "/Holded/Accounts?mismatched=true", noLedger, LedgerCopyRows(s.LedgerCopyDiffers));

        rows.AddRange(BookRows(s.Cash, s.Camps));
        rows.AddRange(QueueRows(s.Queue));
        rows.AddRange(BillRows(s.Suppliers.Docs, s.Cash));
        rows.AddRange(UnmatchedRows(s.Unmatched));
        rows.AddRange(TaxRows(s.Ledger));
        rows.AddRange(PushingRows(s.Expenses));
        rows.AddRange(WaitingPayoutRows(s.Transfers, s.Cash));

        return ([.. rows.OrderBy(r => r.Section).ThenBy(r => r.Kind)], notShown, checks);
    }

    internal static IEnumerable<FinanceTodoRow> AccountRows(FinanceCashTable? cash) =>
        (cash?.Rows ?? [])
            .Where(r => r.Unexplained is { } u && (u != 0m || r.UnexplainedLines > 0 || r.OrdersInReview.Count > 0))
            .Select(r => new FinanceTodoRow(FinanceTodoKind.AccountUnexplained, $"Explain the gap on {r.Name}",
                r.ResearchUrl,
                (r.UnexplainedSince is { } since
                    ? $"{Count(r.UnexplainedLines, "bank line", "bank lines")} nobody has explained, since {since.ToDate()}"
                      + (r.Remainder == 0m ? "" : $"; {r.Remainder.ToEuro()} not among the bank lines Humans reads")
                    : r.Remainder != 0m ? $"{r.Remainder.ToEuro()} not among the bank lines Humans reads"
                    : $"Holded says {r.Holded.ToEuro()}, " + r.Kind switch
                    {
                        FinanceCashKind.Pleo => "Pleo's wallet",
                        FinanceCashKind.Stripe => "Stripe",
                        _ => "the bank feed",
                    } + $" {r.Really!.Value.ToEuro()}"
                    + (r.StillToBook is { } still && still != 0m ? $", {still.ToEuro()} still to book" : ""))
                + (r.OrdersInReview.Count == 0 ? ""
                    : $", {Count(r.OrdersInReview.Count, "camp booking", "camp bookings")} in review"),
                r.Unexplained));

    internal static IEnumerable<FinanceTodoRow> ExpenseMismatches(ExpenseReconReport recon)
    {
        const string url = "/Finance/ExpenseRecon";
        foreach (var l in recon.Lines.Where(l => l.IsProblem))
        {
            var twice = l.Status == ExpenseReconLineStatus.Duplicated;
            // Read off the ledger, so it is shown where the ledger is compared; the duplicates page lists documents.
            yield return new FinanceTodoRow(FinanceTodoKind.ExpenseMismatch,
                twice ? "Remove a doubled expense line" : "Find a missing expense line", url,
                // The marker is the push's own, not part of what was bought.
                $"{l.Description.Replace(ExpenseRecon.DescriptionMarker, "", StringComparison.Ordinal)}, {l.DocumentDate.ToDate()}",
                -l.ExpectedAmount * (twice ? Math.Max(1, l.DuplicateEntryNumbers.Count) : 1), l.CreditorUserId);
        }
        foreach (var o in recon.Orphans)
            yield return new FinanceTodoRow(FinanceTodoKind.ExpenseMismatch, "Check a purchase with no expense line", url,
                $"Entry {o.EntryNumber.ToString(CultureInfo.InvariantCulture)} of {o.Date.ToDate()}", -o.Amount,
                WhatUrl: $"/Holded/Entries/{o.EntryNumber.ToString(CultureInfo.InvariantCulture)}");
    }

    private static IEnumerable<FinanceTodoRow> ChangedCardRows(PleoLedgerView pleo) =>
        pleo.Changes.Select(c => new FinanceTodoRow(FinanceTodoKind.CardEntriesChanged, "Correct a changed card entry",
            // The row's own wording is the text written into Holded's books; the Pleo page shows it.
            PleoUrl, $"{c.Entry?.MerchantName ?? "An entry gone from Pleo"}: Pleo and Holded no longer agree", null));

    private static IEnumerable<FinanceTodoRow> DoubledCardRows(PleoLedgerView pleo) =>
        pleo.Duplicates.Select(d => new FinanceTodoRow(FinanceTodoKind.CardBookedTwice, "Delete a doubled card purchase",
            PleoUrl,
            $"{pleo.Spend.FirstOrDefault(r => string.Equals(r.Entry.Id, d.PleoId, StringComparison.Ordinal))?.Entry.MerchantName ?? "A card entry"}, {Count(d.HoldedUrls.Count, "purchase", "purchases")} in Holded",
            null));

    private static IEnumerable<FinanceTodoRow> LedgerCopyRows(IReadOnlyList<int> accounts) =>
        accounts.Order().Select(n =>
        {
            var number = n.ToString(CultureInfo.InvariantCulture);
            return new FinanceTodoRow(FinanceTodoKind.LedgerCopyDiffers, "Check our copy of an account",
                "/Holded/Accounts?mismatched=true", $"Account {number} does not add up to Holded's balance", null,
                WhatUrl: $"/Holded/Accounts/{number}");
        });

    /// <summary>Documents booked twice, accounts in debit, and the members ready to be paid. A member's row shows the
    /// member, never the account's name, which is their legal name. <see cref="CreditorAccountRow.Balance"/> is
    /// Σdebit − Σcredit, so positive is owed to us.</summary>
    internal static IEnumerable<FinanceTodoRow> CreditorRows(IReadOnlyList<CreditorAccountRow> accounts)
    {
        foreach (var a in accounts)
        {
            var number = a.SupplierAccountNum.ToString(CultureInfo.InvariantCulture);
            var url = $"{CreditorsUrl}/{number}";
            var member = a.Bindings.Count > 0 ? a.Bindings[0].UserId : (Guid?)null;
            if (a.HasDuplicateDocuments == true)
                yield return new FinanceTodoRow(FinanceTodoKind.DoubledExpenses, "Remove documents booked twice",
                    "/Finance/HoldedDuplicates", $"Account {number}", null, member, WhatUrl: $"/Holded/Accounts/{number}");
            if (a.Balance is > 0m and var debit)
                yield return member is null
                    ? new FinanceTodoRow(FinanceTodoKind.SuppliersInDebit,
                        $"Check {(string.IsNullOrWhiteSpace(a.Name) ? number : a.Name)}'s account", url,
                        "We have paid more than they billed", debit)
                    : new FinanceTodoRow(FinanceTodoKind.MembersOweUs, "Collect from a member", url,
                        $"Account {number} shows they owe us", debit, member, WhatUrl: $"/Holded/Accounts/{number}");
        }

        var owed = accounts.Where(a => a.Bindings.Count > 0 && a.OwedToMember > 0m && a.PendingPayoutFileName is null)
            .ToList();
        if (owed.Count == 0) yield break;
        var ready = owed.Where(a => a.NotPayableReason is null).ToList();
        var blocked = owed.Count - ready.Count;
        yield return new FinanceTodoRow(FinanceTodoKind.MembersWeOwe, "Pay members", CreditorsUrl,
            $"{ready.Count.ToString(CultureInfo.InvariantCulture)} ready"
            + (blocked == 0 ? "" : $", {blocked.ToString(CultureInfo.InvariantCulture)} cannot be paid yet"),
            -ready.Sum(a => a.OwedToMember));
    }

    /// <summary>The duplicates page's own check, from the plan it lists.</summary>
    internal static FinanceCheck DuplicatesCheck(HoldedDuplicatesVm plan) =>
        new("Expense documents booked twice", "Expense lines and Holded's documents", "/Finance/HoldedDuplicates",
            plan.Error,
            [.. plan.Members.Where(m => m.DeletableCount + m.RefusedCount > 0).Select(m => new FinanceTodoRow(
                FinanceTodoKind.DoubledExpenses, "Remove documents booked twice", "/Finance/HoldedDuplicates",
                m.ContactName, m.DeletableTotal == 0m ? null : -m.DeletableTotal, m.UserId))]);

    /// <summary>The Expense recon page's own check, from the report it lists.</summary>
    internal static FinanceCheck ExpensesCheck(ExpenseReconReport report) =>
        new("Expense reports against Holded", "Approved expense lines and Holded's purchases", "/Finance/ExpenseRecon",
            report.IsAvailable ? null : report.UnavailableReason, [.. ExpenseMismatches(report)]);

    /// <summary>The supplier bills check over <paramref name="groups"/>: every year's on To do and Breaks, the page's
    /// own on Supplier recon.</summary>
    internal static FinanceCheck BillsCheck(IReadOnlyList<SupplierDuplicateGroup> groups, Instant? docsSyncedAt) =>
        new("Supplier bills booked twice", "Holded's purchase documents against each other", SupplierReconUrl,
            docsSyncedAt is null ? DocsUnread : null, [.. DoubledBills(groups)]);

    /// <summary>One row per possible double: what may be paid twice is every copy but one. A document hanging on two
    /// bills is one payment at risk, so it counts in the first group only.</summary>
    internal static IEnumerable<FinanceTodoRow> DoubledBills(IReadOnlyList<SupplierDuplicateGroup> groups)
    {
        var counted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var g in groups.OrderByDescending(g => g.Amount))
        {
            var copies = g.Docs.Skip(1).Count(d => counted.Add(d.Id));
            var url = $"{SupplierReconUrl}?year={g.Docs.Max(d => d.Date.Year).ToString(CultureInfo.InvariantCulture)}";
            yield return new FinanceTodoRow(FinanceTodoKind.DoubledBills, $"Check {g.Docs[0].ContactName}'s bills", url,
                $"{Count(g.Docs.Count, "bill", "bills")} for the same amount since {g.Docs.Min(d => d.Date).ToDate()}, one may be a double",
                copies == 0 ? null : -g.Amount * copies);
        }
    }

    /// <summary>The cash table's still-to-book items by queue, so the rows add up to Overview's figure.</summary>
    internal static IEnumerable<FinanceTodoRow> BookRows(
        FinanceCashTable? cash, IReadOnlyList<AccountingCampInvoicingDto> camps)
    {
        var queues = (cash?.Items ?? []).ToLookup(i => i.Kind);
        FinanceTodoRow Row(FinanceTodoKind kind, string name, string url, string what) =>
            new(kind, name, url, what, queues[kind].Sum(i => i.Amount));

        if (queues[FinanceTodoKind.CardSpend].ToList() is { Count: > 0 } spend)
        {
            var ready = spend.Count(i => i.Ready);
            var rest = spend.Count - ready;
            yield return Row(FinanceTodoKind.CardSpend, "Book card spend", PleoUrl,
                Count(ready, "entry ready", "entries ready")
                + (rest == 0 ? "" : $", {Count(rest, "needs attention", "need attention")}"));
        }
        // The bank's side and Pleo's cancel out, so the row says what moved.
        if (queues[FinanceTodoKind.CardTopUps].ToList() is { Count: > 0 } topUps)
        {
            var moved = Math.Max(topUps.Where(i => i.Amount > 0m).Sum(i => i.Amount),
                -topUps.Where(i => i.Amount < 0m).Sum(i => i.Amount));
            yield return Row(FinanceTodoKind.CardTopUps, "Book card top-ups", PleoUrl,
                $"{moved.ToEuro()} from the bank to Pleo, not in Holded yet");
        }

        var paid = queues[FinanceTodoKind.CampPayments].Select(i => i.Ref).ToHashSet(StringComparer.Ordinal);
        var toInvoice = camps.Where(IsReadyToInvoice).Select(o => o.OrderId.ToString()).ToList();
        if (paid.Count > 0 || toInvoice.Count > 0)
        {
            var orders = paid.Union(toInvoice, StringComparer.Ordinal).ToList();
            var url = orders.Count == 1 ? $"{StoreUrl}/Order/{orders[0]}" : StoreUrl;
            yield return Row(FinanceTodoKind.CampPayments,
                toInvoice.Count == 0 ? "Book camp payments" : "Invoice camp payments", url,
                $"{Count(orders.Count, "order", "orders")}, {toInvoice.Count.ToString(CultureInfo.InvariantCulture)} ready to invoice");
        }
        if (queues[FinanceTodoKind.PayoutsPaid].Any())
            yield return Row(FinanceTodoKind.PayoutsPaid, "Book paid payouts", SepaUrl,
                Count(queues[FinanceTodoKind.PayoutsPaid].Count(), "transfer the bank has paid",
                    "transfers the bank has paid"));
        if (queues[FinanceTodoKind.SupplierBillsPaid].Any())
            yield return Row(FinanceTodoKind.SupplierBillsPaid, "Link paid supplier bills", SupplierReconUrl,
                Count(queues[FinanceTodoKind.SupplierBillsPaid].Count(), "bank line matches its bill",
                    "bank lines, each matches one bill"));
        if (queues[FinanceTodoKind.StripeReserve].Any())
            yield return Row(FinanceTodoKind.StripeReserve, "Check the Stripe reserve", "/Finance/StripeRecon",
                "Held back by Stripe, still in Holded's balance");
    }

    internal static IEnumerable<FinanceTodoRow> QueueRows(IReadOnlyList<ExpenseReportDto> queue)
    {
        const string url = "/Expenses/Review";
        var finance = queue.Where(r => r.Status == ExpenseReportStatus.CoordinatorEndorsed).ToList();
        if (finance.Count > 0)
            yield return new FinanceTodoRow(FinanceTodoKind.ExpenseReports, "Approve expense reports", url,
                Count(finance.Count, "report", "reports"), -finance.Sum(r => r.Payable));
        var coordinator = queue.Where(r => r.Status == ExpenseReportStatus.Submitted).ToList();
        if (coordinator.Count > 0)
            yield return new FinanceTodoRow(FinanceTodoKind.ReportsWithCoordinator, "Reports with coordinators", url,
                Count(coordinator.Count, "expense report", "expense reports"), -coordinator.Sum(r => r.Payable));
    }

    /// <summary>Whether the bank feed could be read and its lines told apart.</summary>
    private static bool BankRead(FinanceCashTable? cash) =>
        cash?.Rows.Any(r => r.Kind == FinanceCashKind.Bank && r.Unknown is null) == true;

    /// <summary>Approved supplier documents with something still to pay, of any year, oldest first. A pro forma is
    /// one.</summary>
    internal static IEnumerable<SupplierDocVm> OwingBills(IReadOnlyList<SupplierDocVm> docs) =>
        docs.Where(d => d.Payment is SupplierDocPayment.Unpaid or SupplierDocPayment.PartlyPaid).OrderBy(d => d.Date);

    /// <summary>The owing bills no bank line pays, at what is still owed. One an unexplained line may have paid says
    /// so.</summary>
    internal static IEnumerable<FinanceTodoRow> BillRows(IReadOnlyList<SupplierDocVm> docs, FinanceCashTable? cash)
    {
        var atBank = (cash?.Items ?? []).Where(i => i.Kind == FinanceTodoKind.SupplierBillsPaid)
            .Select(i => i.Ref).ToHashSet(StringComparer.Ordinal);
        var unpaid = OwingBills(docs).Where(d => !atBank.Contains(d.Id)).ToList();
        if (unpaid.Count == 0) yield break;
        var doubtful = (cash?.Rows ?? []).SelectMany(r => r.MaybePaid ?? []).ToHashSet(StringComparer.Ordinal);
        var maybe = unpaid.Count(d => doubtful.Contains(d.Id));
        var what = Count(unpaid.Count, "bill", "bills")
            + (maybe == 0 ? "" : $", {maybe.ToString(CultureInfo.InvariantCulture)} may already be paid")
            + (BankRead(cash) ? "" : "; payments at the bank could not be checked");
        yield return new FinanceTodoRow(FinanceTodoKind.UnpaidBills, "Pay suppliers", "/Finance/Pay#suppliers",
            what, -unpaid.Sum(d => d.PaymentsPending!.Value));
    }

    private static bool IsReadyToInvoice(AccountingCampInvoicingDto o) =>
        o.State == OrderState.Open && o.BalanceEur == 0m && o.IssueRefusal is null;

    /// <summary>Open orders only. <see cref="AccountingCampInvoicingDto.BalanceEur"/> is positive while the camp owes
    /// us and negative while we owe it a refund.</summary>
    internal static IEnumerable<FinanceTodoRow> CampRows(IReadOnlyList<AccountingCampInvoicingDto> camps)
    {
        var open = camps.Where(o => o.State == OrderState.Open).ToList();
        static string Url(List<AccountingCampInvoicingDto> orders) =>
            orders.Count == 1 ? $"{StoreUrl}/Order/{orders[0].OrderId}" : StoreUrl;
        FinanceTodoRow? Balance(FinanceTodoKind kind, string name, List<AccountingCampInvoicingDto> orders) =>
            orders.Count == 0 ? null : new(kind, name, Url(orders),
                Count(orders.Count, "camp", "camps"), orders.Sum(o => o.BalanceEur));

        foreach (var o in camps.Where(o => o.UnbookedCardEur is null || o.UnbookedBankEur is null))
            yield return new FinanceTodoRow(FinanceTodoKind.BookingNeedsReview, $"Review {o.CampName}'s booking",
                $"{StoreUrl}/Order/{o.OrderId}", "Its invoice is only half booked in Holded", null);

        if (Balance(FinanceTodoKind.CampRefunds, "Refund camps", [.. open.Where(o => o.BalanceEur < 0m)]) is { } refunds)
            yield return refunds;
        if (Balance(FinanceTodoKind.CampsOweUs, "Camps that still owe us", [.. open.Where(o => o.BalanceEur > 0m)]) is { } owing)
            yield return owing;
        foreach (var o in open.Where(o => o.BalanceEur == 0m && o.IssueRefusal is not null).OrderBy(o => o.CreatedAt))
            yield return new FinanceTodoRow(FinanceTodoKind.CampsNotReady, $"Complete {o.CampName}'s order",
                $"{StoreUrl}/Order/{o.OrderId}", $"Cannot be invoiced yet: {o.IssueRefusal}", null);
    }

    private static IEnumerable<FinanceTodoRow> UnmatchedRows(IReadOnlyList<UnmatchedDocRow> docs)
    {
        const string url = "/Finance/HoldedUnmatched";
        if (docs.Count > 0)
            yield return new FinanceTodoRow(FinanceTodoKind.UnmatchedPurchases, "Give purchases a department", url,
                Count(docs.Count, "document", "documents"), -docs.Sum(d => d.Total));
    }

    private static IEnumerable<FinanceTodoRow> TaxRows(FinanceLedgerCardsVm? ledger) =>
        (ledger?.TaxFilings ?? []).OrderBy(f => f.DueDate).Select(f =>
        {
            var url = string.Create(CultureInfo.InvariantCulture,
                $"/Finance/TaxForms?year={f.Year}&quarter={f.Quarter}");
            return new FinanceTodoRow(FinanceTodoKind.TaxDue,
                string.Create(CultureInfo.InvariantCulture, $"Modelo {f.Model}, Q{f.Quarter} {f.Year}"), url,
                $"Due {f.DueDate.ToDate()}{(f.IsComplete ? "" : ", quarter so far")}", -f.Amount);
        });

    private static IEnumerable<FinanceTodoRow> PushingRows(ExpenseReconReport recon)
    {
        const string url = "/Finance/ExpenseRecon";
        var pending = recon.Lines.Where(l => l.Status == ExpenseReconLineStatus.Pending).ToList();
        if (pending.Count > 0)
            yield return new FinanceTodoRow(FinanceTodoKind.ExpensesPushing, "Expense lines on their way", url,
                Count(pending.Count, "approved line not in Holded yet", "approved lines not in Holded yet"),
                -pending.Sum(l => l.ExpectedAmount));
    }

    /// <summary>Sent to the bank, not booked, and no bank line pays it yet.</summary>
    private static IEnumerable<FinanceTodoRow> WaitingPayoutRows(
        IReadOnlyList<SepaPayoutTransferRow> transfers, FinanceCashTable? cash)
    {
        var paid = (cash?.Items ?? []).Where(i => i.Kind == FinanceTodoKind.PayoutsPaid)
            .Select(i => i.Ref).ToHashSet(StringComparer.Ordinal);
        var waiting = transfers
            .Where(t => !t.IsBooked && !t.IsWithdrawn && !paid.Contains(t.TransferId.ToString())).ToList();
        if (waiting.Count > 0)
            yield return new FinanceTodoRow(FinanceTodoKind.PayoutsWaiting, "Payouts waiting for the bank", SepaUrl,
                Count(waiting.Count, "transfer", "transfers") + " sent"
                + (BankRead(cash) ? ", no bank line to book yet" : "; payments at the bank could not be checked"),
                -waiting.Sum(t => t.Amount));
    }

    private static string Count(int count, string one, string many) =>
        count.ToString(CultureInfo.InvariantCulture) + " " + (count == 1 ? one : many);
}
