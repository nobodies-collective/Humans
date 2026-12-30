using NodaTime;

namespace Humans.Finance.Models;

/// <summary>Whether the bank has paid a bill, as the cash table tells it. <see cref="Unchecked"/>: the bank could not
/// be read.</summary>
internal enum FinancePayBillState { NotPaid, PaidAtBank, MayBePaid, Unchecked }

/// <summary>An approved supplier document with something still to pay. <paramref name="Lines"/> are the dates of the
/// bank lines that paid it, or may have.</summary>
internal sealed record FinancePayBill(SupplierDocVm Doc, FinancePayBillState State, IReadOnlyList<LocalDate> Lines);

/// <summary>To do's rows for one step. <paramref name="Unread"/> says why a source behind them did not answer; rows
/// that could still be named stay.</summary>
internal sealed record FinancePayStep(IReadOnlyList<FinanceTodoRow> Rows, string? Unread);

/// <summary>/Finance/Pay. <paramref name="SuppliersRow"/> is To do's "Pay suppliers" row, null when nothing is left to
/// pay; <paramref name="LedgerAccounts"/> are the accounts that have a page.</summary>
internal sealed record FinancePayVm(
    FinancePayStep Approve,
    FinancePayStep BankFile,
    FinancePayStep Book,
    IReadOnlyList<FinancePayBill> Bills,
    FinanceTodoRow? SuppliersRow,
    IReadOnlySet<int> LedgerAccounts,
    string? BillsUnread,
    string? BankUnread,
    FinancePayStep Cards);
