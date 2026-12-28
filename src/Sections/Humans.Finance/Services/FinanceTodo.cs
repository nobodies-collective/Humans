using System.Globalization;
using Humans.Base.Extensions;
using Humans.Expenses.Contracts;
using Humans.Finance.Contracts;
using Humans.Finance.Models;
using Humans.Store.Contracts;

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

    internal static (List<FinanceTodoRow> Rows, List<string> NotShown) Build(FinanceTodoSources s)
    {
        var rows = new List<FinanceTodoRow>();
        var notShown = new List<string>();
        void NotShown(string what, string why) => notShown.Add($"{what}: {why.TrimEnd('.')}.");

        if (s.Cash is null) NotShown("Cash accounts", "The Holded ledger mirror has never synced");
        foreach (var row in s.Cash?.Rows ?? [])
            if (row.Unknown is { } why) NotShown(row.Name, why);
        if (s.Suppliers.DocsSyncedAt is null)
            NotShown("Supplier bills", "Holded's purchase documents have not been mirrored yet");
        if (s.CreditorsUnavailable is { } creditors) NotShown("Creditor accounts", creditors);
        if (!s.Expenses.IsAvailable) NotShown("Expense check", s.Expenses.UnavailableReason!);

        rows.AddRange(AccountRows(s.Cash));
        rows.AddRange(ExpenseMismatches(s.Expenses));
        if (s.CreditorsUnavailable is null)
            rows.AddRange(CreditorRows(s.Creditors, s.Expenses));
        rows.AddRange(DoubledBills(s.Suppliers.Docs));
        rows.AddRange(BookRows(s.Cash, s.Camps));
        rows.AddRange(QueueRows(s.Queue));
        rows.AddRange(BillRows(s.Suppliers.Docs, s.Cash));
        rows.AddRange(CampRows(s.Camps));
        rows.AddRange(UnmatchedRows(s.Unmatched));
        rows.AddRange(TaxRows(s.Ledger));
        rows.AddRange(PushingRows(s.Expenses));
        rows.AddRange(WaitingPayoutRows(s.Transfers, s.Cash));

        return ([.. rows.OrderBy(r => r.Section).ThenBy(r => r.Kind)], notShown);
    }

    internal static IEnumerable<FinanceTodoRow> AccountRows(FinanceCashTable? cash) =>
        (cash?.Rows ?? [])
            .Where(r => r.Unexplained is { } u && (u != 0m || r.UnexplainedLines > 0))
            .Select(r => new FinanceTodoRow(FinanceTodoKind.AccountUnexplained, $"{r.Name} is off", r.ResearchUrl,
                r.UnexplainedSince is { } since
                    ? $"{Count(r.UnexplainedLines, "bank line", "bank lines")} nobody has explained, since {since.ToDate()}"
                    : r.Kind switch
                    {
                        FinanceCashKind.Pleo => "Holded and Pleo's wallet disagree",
                        FinanceCashKind.Stripe => "Holded and Stripe disagree",
                        _ => "Holded and the bank feed disagree",
                    },
                r.Unexplained, "Research", r.ResearchUrl));

    internal static IEnumerable<FinanceTodoRow> ExpenseMismatches(ExpenseReconReport recon)
    {
        const string url = "/Finance/ExpenseRecon";
        foreach (var l in recon.Lines.Where(l => l.IsProblem))
        {
            var twice = l.Status == ExpenseReconLineStatus.Duplicated;
            yield return new FinanceTodoRow(FinanceTodoKind.ExpenseMismatch,
                twice ? "An expense line is booked twice" : "An expense line is not in Holded", url,
                // The marker is the push's own, not part of what was bought.
                $"{l.Description.Replace(ExpenseRecon.DescriptionMarker, "", StringComparison.Ordinal)}, {l.DocumentDate.ToDate()}",
                -l.ExpectedAmount * (twice ? Math.Max(1, l.DuplicateEntryNumbers.Count) : 1),
                "Research", url, l.CreditorUserId);
        }
        foreach (var o in recon.Orphans)
            yield return new FinanceTodoRow(FinanceTodoKind.ExpenseMismatch, "A purchase has no expense line", url,
                $"Entry {o.EntryNumber.ToString(CultureInfo.InvariantCulture)} of {o.Date.ToDate()}", -o.Amount,
                "Research", url,
                WhatUrl: $"/Holded/Entries/{o.EntryNumber.ToString(CultureInfo.InvariantCulture)}");
    }

    /// <summary>Documents booked twice, accounts in debit, and the members ready to be paid. A member's row shows the
    /// member, never the account's name, which is their legal name. <see cref="CreditorAccountRow.Balance"/> is
    /// Σdebit − Σcredit, so positive is owed to us.</summary>
    internal static IEnumerable<FinanceTodoRow> CreditorRows(
        IReadOnlyList<CreditorAccountRow> accounts, ExpenseReconReport recon)
    {
        // The recon and the duplicate-document check see the same doubled purchase from two mirrors.
        var named = recon.Lines
            .Where(l => l.Status == ExpenseReconLineStatus.Duplicated)
            .Select(l => l.LedgerAccountNum)
            .ToHashSet();
        foreach (var a in accounts)
        {
            var number = a.SupplierAccountNum.ToString(CultureInfo.InvariantCulture);
            var url = $"{CreditorsUrl}/{number}";
            var member = a.Bindings.Count > 0 ? a.Bindings[0].UserId : (Guid?)null;
            if (a.HasDuplicateDocuments == true && !named.Contains(a.SupplierAccountNum))
                yield return new FinanceTodoRow(FinanceTodoKind.DoubledExpenses, "Documents are booked twice",
                    "/Finance/HoldedDuplicates", $"Account {number}", null, "Research", "/Finance/HoldedDuplicates",
                    member, WhatUrl: $"/Holded/Accounts/{number}");
            if (a.Balance is > 0m and var debit)
                yield return member is null
                    ? new FinanceTodoRow(FinanceTodoKind.SuppliersInDebit,
                        string.IsNullOrWhiteSpace(a.Name) ? number : a.Name, url, "Supplier account in debit", debit,
                        "Research", url)
                    : new FinanceTodoRow(FinanceTodoKind.MembersOweUs, "A member owes us", url, $"Account {number}",
                        debit, "Research", url, member, WhatUrl: $"/Holded/Accounts/{number}");
        }

        var owed = accounts.Where(a => a.Bindings.Count > 0 && a.OwedToMember > 0m && a.PendingPayoutFileName is null)
            .ToList();
        if (owed.Count == 0) yield break;
        var ready = owed.Where(a => a.NotPayableReason is null).ToList();
        var blocked = owed.Count - ready.Count;
        yield return new FinanceTodoRow(FinanceTodoKind.MembersWeOwe, "Pay members", CreditorsUrl,
            $"{ready.Count.ToString(CultureInfo.InvariantCulture)} ready"
            + (blocked == 0 ? "" : $", {blocked.ToString(CultureInfo.InvariantCulture)} cannot be paid yet"),
            -ready.Sum(a => a.OwedToMember), ready.Count == 0 ? "Open" : "Pay", CreditorsUrl);
    }

    /// <summary>One row per possible double, of any year: what may be paid twice is every copy but one.</summary>
    internal static IEnumerable<FinanceTodoRow> DoubledBills(IReadOnlyList<SupplierDocVm> docs) =>
        SupplierRecon.Duplicates(docs, null)
            .OrderByDescending(g => g.Amount)
            .Select(g =>
            {
                var url = $"{SupplierReconUrl}?year={g.Docs.Max(d => d.Date.Year).ToString(CultureInfo.InvariantCulture)}";
                return new FinanceTodoRow(FinanceTodoKind.DoubledBills, "A bill may be booked twice", url,
                    $"{g.Docs[0].ContactName}, {Count(g.Docs.Count, "bill", "bills")}, since {g.Docs.Min(d => d.Date).ToDate()}",
                    -g.Amount * (g.Docs.Count - 1), "Research", url);
            });

    /// <summary>The cash table's still-to-book items by queue, so the rows add up to Overview's figure.</summary>
    internal static IEnumerable<FinanceTodoRow> BookRows(
        FinanceCashTable? cash, IReadOnlyList<AccountingCampInvoicingDto> camps)
    {
        var queues = (cash?.Items ?? []).ToLookup(i => i.Kind);
        FinanceTodoRow Row(FinanceTodoKind kind, string name, string url, string what, string button) =>
            new(kind, name, url, what, queues[kind].Sum(i => i.Amount), button, url);

        if (queues[FinanceTodoKind.CardSpend].ToList() is { Count: > 0 } spend)
        {
            var ready = spend.Count(i => i.Ready);
            var rest = spend.Count - ready;
            yield return Row(FinanceTodoKind.CardSpend, "Card spend", PleoUrl,
                Count(ready, "entry ready", "entries ready")
                + (rest == 0 ? "" : $", {Count(rest, "needs attention", "need attention")}"), "Book");
        }
        // The bank's side and Pleo's cancel out, so the row says what moved.
        if (queues[FinanceTodoKind.CardTopUps].ToList() is { Count: > 0 } topUps)
        {
            var moved = Math.Max(topUps.Where(i => i.Amount > 0m).Sum(i => i.Amount),
                -topUps.Where(i => i.Amount < 0m).Sum(i => i.Amount));
            yield return Row(FinanceTodoKind.CardTopUps, "Card top-ups", PleoUrl,
                $"{moved.ToEuro()} from the bank to Pleo, not in Holded yet", "Book");
        }

        var paid = queues[FinanceTodoKind.CampPayments].Select(i => i.Ref).ToHashSet(StringComparer.Ordinal);
        var toInvoice = camps.Where(IsReadyToInvoice).Select(o => o.OrderId.ToString()).ToList();
        if (paid.Count > 0 || toInvoice.Count > 0)
        {
            var orders = paid.Union(toInvoice, StringComparer.Ordinal).ToList();
            var url = orders.Count == 1 ? $"{StoreUrl}/Order/{orders[0]}" : StoreUrl;
            yield return Row(FinanceTodoKind.CampPayments, "Camp payments", url,
                $"{Count(orders.Count, "order", "orders")}, {toInvoice.Count.ToString(CultureInfo.InvariantCulture)} ready to invoice",
                toInvoice.Count == 0 ? "Open" : "Issue invoices");
        }
        if (queues[FinanceTodoKind.PayoutsPaid].Any())
            yield return Row(FinanceTodoKind.PayoutsPaid, "Payouts the bank has paid", SepaUrl,
                Count(queues[FinanceTodoKind.PayoutsPaid].Count(), "transfer with its bank line",
                    "transfers, each with its bank line"),
                "Book");
        if (queues[FinanceTodoKind.SupplierBillsPaid].Any())
            yield return Row(FinanceTodoKind.SupplierBillsPaid, "Supplier bills paid at the bank", SupplierReconUrl,
                Count(queues[FinanceTodoKind.SupplierBillsPaid].Count(), "bank line matches its bill",
                    "bank lines, each matches one bill"), "Link");
        if (queues[FinanceTodoKind.StripeReserve].Any())
            yield return Row(FinanceTodoKind.StripeReserve, "Reserve Stripe holds", "/Finance/StripeRecon",
                "Out of Stripe's balance, still in Holded's", "Research");
    }

    internal static IEnumerable<FinanceTodoRow> QueueRows(IReadOnlyList<ExpenseReportDto> queue)
    {
        const string url = "/Expenses/Review";
        var finance = queue.Where(r => r.Status == ExpenseReportStatus.CoordinatorEndorsed).ToList();
        if (finance.Count > 0)
            yield return new FinanceTodoRow(FinanceTodoKind.ExpenseReports, "Approve", url,
                Count(finance.Count, "expense report", "expense reports"), -finance.Sum(r => r.Payable), "Review", url);
        var coordinator = queue.Where(r => r.Status == ExpenseReportStatus.Submitted).ToList();
        if (coordinator.Count > 0)
            yield return new FinanceTodoRow(FinanceTodoKind.ReportsWithCoordinator, "With coordinators", url,
                Count(coordinator.Count, "expense report", "expense reports"), -coordinator.Sum(r => r.Payable),
                "Review", url);
    }

    /// <summary>Unpaid and part-paid bills of any year that no bank line pays, at what is still owed.</summary>
    internal static IEnumerable<FinanceTodoRow> BillRows(IReadOnlyList<SupplierDocVm> docs, FinanceCashTable? cash)
    {
        var atBank = (cash?.Items ?? []).Where(i => i.Kind == FinanceTodoKind.SupplierBillsPaid)
            .Select(i => i.Ref).ToHashSet(StringComparer.Ordinal);
        var unpaid = docs.Where(d => d.Payment is SupplierDocPayment.Unpaid or SupplierDocPayment.PartlyPaid
                                     && !atBank.Contains(d.Id))
            .OrderBy(d => d.Date).ToList();
        if (unpaid.Count == 0) yield break;
        yield return new FinanceTodoRow(FinanceTodoKind.UnpaidBills, "Pay suppliers", SupplierReconUrl,
            Count(unpaid.Count, "bill", "bills"), -unpaid.Sum(d => d.PaymentsPending!.Value), "Pay", SupplierReconUrl,
            Details: [.. unpaid.Select(d => new FinanceTodoDetail(
                $"{d.ContactName} {d.DocNumber}, {d.Date.ToDate()}", d.HoldedUrl, -d.PaymentsPending!.Value))]);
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
                Count(orders.Count, "camp", "camps"), orders.Sum(o => o.BalanceEur), "Open", Url(orders));

        foreach (var o in camps.Where(o => o.UnbookedCardEur is null || o.UnbookedBankEur is null))
            yield return new FinanceTodoRow(FinanceTodoKind.BookingNeedsReview, "An invoice booking needs review",
                $"{StoreUrl}/Order/{o.OrderId}", o.CampName, null, "Research", $"{StoreUrl}/Order/{o.OrderId}");

        if (Balance(FinanceTodoKind.CampRefunds, "Camp refunds", [.. open.Where(o => o.BalanceEur < 0m)]) is { } refunds)
            yield return refunds;
        if (Balance(FinanceTodoKind.CampsOweUs, "Camps that still owe us", [.. open.Where(o => o.BalanceEur > 0m)]) is { } owing)
            yield return owing;
        foreach (var o in open.Where(o => o.BalanceEur == 0m && o.IssueRefusal is not null).OrderBy(o => o.CreatedAt))
            yield return new FinanceTodoRow(FinanceTodoKind.CampsNotReady, o.CampName, $"{StoreUrl}/Order/{o.OrderId}",
                $"Cannot be invoiced yet: {o.IssueRefusal}", null, "Open", $"{StoreUrl}/Order/{o.OrderId}");
    }

    private static IEnumerable<FinanceTodoRow> UnmatchedRows(IReadOnlyList<UnmatchedDocRow> docs)
    {
        const string url = "/Finance/HoldedUnmatched";
        if (docs.Count > 0)
            yield return new FinanceTodoRow(FinanceTodoKind.UnmatchedPurchases, "Purchases with no department", url,
                Count(docs.Count, "document", "documents"), -docs.Sum(d => d.Total), "Assign", url);
    }

    private static IEnumerable<FinanceTodoRow> TaxRows(FinanceLedgerCardsVm? ledger) =>
        (ledger?.TaxFilings ?? []).OrderBy(f => f.DueDate).Select(f =>
        {
            var url = string.Create(CultureInfo.InvariantCulture,
                $"/Finance/TaxForms?year={f.Year}&quarter={f.Quarter}");
            return new FinanceTodoRow(FinanceTodoKind.TaxDue,
                string.Create(CultureInfo.InvariantCulture, $"Modelo {f.Model}, Q{f.Quarter} {f.Year}"), url,
                $"Due {f.DueDate.ToDate()}{(f.IsComplete ? "" : ", quarter so far")}", -f.Amount, "Tax forms", url);
        });

    private static IEnumerable<FinanceTodoRow> PushingRows(ExpenseReconReport recon)
    {
        const string url = "/Finance/ExpenseRecon";
        var pending = recon.Lines.Where(l => l.Status == ExpenseReconLineStatus.Pending).ToList();
        if (pending.Count > 0)
            yield return new FinanceTodoRow(FinanceTodoKind.ExpensesPushing, "On its way to Holded", url,
                Count(pending.Count, "approved expense line", "approved expense lines"),
                -pending.Sum(l => l.ExpectedAmount), "Open", url);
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
            yield return new FinanceTodoRow(FinanceTodoKind.PayoutsWaiting, "Payouts sent to the bank", SepaUrl,
                Count(waiting.Count, "transfer", "transfers") + ", no bank line to book yet",
                -waiting.Sum(t => t.Amount), "Open", SepaUrl);
    }

    private static string Count(int count, string one, string many) =>
        count.ToString(CultureInfo.InvariantCulture) + " " + (count == 1 ? one : many);
}
