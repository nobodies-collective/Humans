using Humans.Finance.Models;

namespace Humans.Finance.Services;

/// <summary>/Finance/Pay. Pure over what To do is built from: the steps are To do's own rows and a bill's state is
/// the cash table's claim, so the pages cannot differ.</summary>
internal static class FinancePay
{
    private const string NoDocs = "Holded's purchase documents have not been mirrored yet";
    private const string NoLedger = "The Holded ledger mirror has never synced";

    internal static FinancePayVm Build(FinanceTodoSources s)
    {
        var rows = FinanceTodo.Build(s).Rows;
        IReadOnlyList<FinanceTodoRow> Of(params FinanceTodoKind[] kinds) =>
            [.. kinds.SelectMany(k => rows.Where(r => r.Kind == k))];

        var bank = s.Cash?.Rows.FirstOrDefault(r => r.Kind == FinanceCashKind.Bank);
        var bankUnread = s.Cash is null ? NoLedger
            : bank is null ? "No bank account is set up"
            : bank.Unknown;
        var openTransfers = s.Transfers.Any(t => !t.IsBooked && !t.IsWithdrawn);

        var atBank = (s.Cash?.Items ?? []).Where(i => i.Kind == FinanceTodoKind.SupplierBillsPaid)
            .ToDictionary(i => i.Ref!, i => i.Date, StringComparer.Ordinal);
        var doubtful = (s.Cash?.Rows ?? []).SelectMany(r => r.MaybePaid ?? []).ToHashSet(StringComparer.Ordinal);
        var maybeLines = (bank?.MaybeLines ?? []).ToLookup(l => l.DocId, l => l.Date, StringComparer.Ordinal);

        FinancePayBill Bill(SupplierDocVm d)
        {
            if (atBank.TryGetValue(d.Id, out var paid))
                return new(d, FinancePayBillState.PaidAtBank, paid is { } date ? [date] : []);
            if (doubtful.Contains(d.Id))
                return new(d, FinancePayBillState.MayBePaid, [.. maybeLines[d.Id].Order()]);
            return new(d, bankUnread is null ? FinancePayBillState.NotPaid : FinancePayBillState.Unchecked, []);
        }

        return new FinancePayVm(
            new(Of(FinanceTodoKind.ExpenseReports, FinanceTodoKind.ReportsWithCoordinator), null),
            // Without a ledger every account reads as owing nothing.
            new(Of(FinanceTodoKind.MembersWeOwe), s.CreditorsUnavailable ?? (s.Cash is null ? NoLedger : null)),
            // With nothing sent there is nothing to book, whatever the bank says.
            new(Of(FinanceTodoKind.PayoutsPaid, FinanceTodoKind.PayoutsWaiting), openTransfers ? bankUnread : null),
            s.Suppliers.DocsSyncedAt is null ? [] : Grouped(FinanceTodo.OwingBills(s.Suppliers.Docs).Select(Bill)),
            Of(FinanceTodoKind.UnpaidBills).FirstOrDefault(),
            s.Suppliers.LedgerAccounts,
            s.Suppliers.DocsSyncedAt is null ? NoDocs : null,
            bankUnread,
            new(Of(FinanceTodoKind.CardSpend, FinanceTodoKind.CardTopUps),
                s.Cash is null ? NoLedger : s.Pleo.Wallet is null ? "Pleo has not been swept yet" : null));
    }

    private static List<FinancePayGroup> Grouped(IEnumerable<FinancePayBill> bills) =>
    [
        .. bills.GroupBy(b => b.State == FinancePayBillState.PaidAtBank ? FinancePayBillGroup.PaidAtBank
                : b.Doc.IsProforma ? FinancePayBillGroup.ProForma : FinancePayBillGroup.ToPay)
            .OrderBy(g => g.Key)
            .Select(g => new FinancePayGroup(g.Key, g.Sum(b => -b.Doc.PaymentsPending!.Value), [.. g])),
    ];
}
