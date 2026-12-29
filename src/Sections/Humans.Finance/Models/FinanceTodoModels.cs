using Humans.Finance.Contracts;
using Humans.Store.Contracts;
using NodaTime;

namespace Humans.Finance.Models;

/// <summary>To do's sections, in the order to work in.</summary>
internal enum FinanceTodoSection { Fix, Book, Pay, Tidy, ComingUp }

/// <summary>What a row is about. Each kind belongs to one section (<see cref="FinanceTodoKinds.Section"/>).</summary>
internal enum FinanceTodoKind
{
    AccountUnexplained,
    ExpenseMismatch,
    DoubledExpenses,
    DoubledBills,
    BookingNeedsReview,
    SuppliersInDebit,
    MembersOweUs,
    CardEntriesChanged,
    CardBookedTwice,
    LedgerCopyDiffers,
    CardSpend,
    CardTopUps,
    CampPayments,
    PayoutsPaid,
    SupplierBillsPaid,
    StripeReserve,
    ExpenseReports,
    MembersWeOwe,
    UnpaidBills,
    CampRefunds,
    UnmatchedPurchases,
    CampsNotReady,
    TaxDue,
    CampsOweUs,
    ReportsWithCoordinator,
    ExpensesPushing,
    PayoutsWaiting,
}

internal static class FinanceTodoKinds
{
    public static FinanceTodoSection Section(this FinanceTodoKind kind) => kind switch
    {
        <= FinanceTodoKind.LedgerCopyDiffers => FinanceTodoSection.Fix,
        <= FinanceTodoKind.StripeReserve => FinanceTodoSection.Book,
        <= FinanceTodoKind.CampRefunds => FinanceTodoSection.Pay,
        <= FinanceTodoKind.CampsNotReady => FinanceTodoSection.Tidy,
        _ => FinanceTodoSection.ComingUp,
    };
}

/// <summary>One row. <paramref name="Name"/> says what to do and links <paramref name="Url"/>, the page that does it.
/// <paramref name="Amount"/> is from the association's side (plus is money in), null when the row is not about an
/// amount. <paramref name="Member"/> is shown under the name; <paramref name="Details"/> are the
/// items a row stands for when no page lists them; <paramref name="WhatUrl"/> links <paramref name="What"/> when it
/// names an account or entry.</summary>
internal sealed record FinanceTodoRow(
    FinanceTodoKind Kind, string Name, string Url, string What, decimal? Amount,
    Guid? Member = null, IReadOnlyList<FinanceTodoDetail>? Details = null, string? WhatUrl = null)
{
    public FinanceTodoSection Section => Kind.Section();
}

/// <summary>An item behind a row; <paramref name="Url"/> leads into Holded.</summary>
internal sealed record FinanceTodoDetail(string Name, string Url, decimal Amount);

/// <summary>One comparison of two records of the same money. <paramref name="Rows"/> are its Fix rows on To do, so the
/// two pages cannot differ. <paramref name="Unread"/> says why a source did not answer; <paramref name="Cash"/> is set
/// on a cash account's check and carries the sum.</summary>
internal sealed record FinanceCheck(
    string Name, string Records, string Url, string? Unread, IReadOnlyList<FinanceTodoRow> Rows,
    FinanceCashRow? Cash = null)
{
    public bool IsOff => Rows.Count > 0;

    public bool IsUnread => !IsOff && Unread is not null;

    /// <summary>Null when no row is about an amount.</summary>
    public decimal? Amount => Rows.Any(r => r.Amount is not null) ? Rows.Sum(r => r.Amount ?? 0m) : null;
}

/// <summary>The camp order a refund's bank line is recorded on.</summary>
internal sealed record FinanceCampRefund(Guid OrderId, string CampName);

/// <summary>/Finance/ToDo, and the count /Finance links to it with. <paramref name="NotShown"/> names every source
/// that could not be read.</summary>
internal sealed record FinanceTodoVm(
    LocalDate Today,
    DateTimeZone Zone,
    FinanceCashTable? Cash,
    FinanceLedgerCardsVm? Ledger,
    Instant? LedgerSyncedAt,
    IReadOnlyList<FinanceTodoRow> Rows,
    IReadOnlyList<string> NotShown,
    IReadOnlyList<ManualTodoItemVm> ManualItems,
    decimal ReceivedNotBooked = 0m,
    IReadOnlyList<FinanceCheck>? Checks = null,
    IReadOnlyDictionary<string, FinanceCampRefund>? CampRefundLines = null)
{
    public int NeedCount => Rows.Count(r => r.Section != FinanceTodoSection.ComingUp) + ManualItems.Count;

    public int BreakCount => Rows.Count(r => r.Section == FinanceTodoSection.Fix);

    public int AgeDays(ManualTodoItemVm item) =>
        Period.Between(item.CreatedAt.InZone(Zone).Date, Today, PeriodUnits.Days).Days;
}

/// <summary>What the rows are built from. <paramref name="Camps"/> covers this year
/// and last. <paramref name="Suppliers"/> supplies the purchase documents; its bank lines are already in
/// <paramref name="Cash"/>.</summary>
internal sealed record FinanceTodoSources(
    FinanceCashTable? Cash,
    FinanceLedgerCardsVm? Ledger,
    IReadOnlyList<CreditorAccountRow> Creditors,
    string? CreditorsUnavailable,
    ExpenseReconReport Expenses,
    SupplierReconVm Suppliers,
    IReadOnlyList<SepaPayoutTransferRow> Transfers,
    IReadOnlyList<Humans.Expenses.Contracts.ExpenseReportDto> Queue,
    IReadOnlyList<UnmatchedDocRow> Unmatched,
    IReadOnlyList<AccountingCampInvoicingDto> Camps,
    PleoReconcileVm Pleo,
    IReadOnlyList<int> LedgerCopyDiffers);

/// <summary>An open manual item, as the finance admin typed it.</summary>
internal sealed record ManualTodoItemVm(Guid Id, string Text, decimal? Amount, Instant CreatedAt);
