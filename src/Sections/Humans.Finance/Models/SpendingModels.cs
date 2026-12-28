using NodaTime;

namespace Humans.Finance.Models;

/// <summary>/Finance/Spending's measures, from the association's side: spending and budgets are negative. Null is
/// "nothing to say here" (no budget) or a source that could not be read, never zero.</summary>
internal sealed record SpendingFigures(
    decimal? Budget, decimal? Actual, decimal? Store, decimal? Committed, decimal? Left, decimal? Ledger);

internal sealed record SpendingLine(LocalDate Date, int EntryNumber, string? Description, decimal Amount);

/// <summary>A group of the account-name path, an expense account, or (no <paramref name="Account"/>, no
/// <paramref name="Children"/>) a budget category or Store counterparty with no account. <paramref name="Id"/> is
/// stable across requests; <paramref name="OverBudget"/> counts the rows below whose Left is negative.
/// <paramref name="OtherBudgetYear"/> is set on an account only another year's budget maps to.</summary>
internal sealed record SpendingRow(
    string Id,
    string Name,
    int? Account,
    SpendingFigures Figures,
    IReadOnlyList<SpendingRow> Children,
    IReadOnlyList<SpendingLine> Lines,
    IReadOnlyList<Guid> Categories,
    int StoreOrders,
    IReadOnlyList<string> StoreProducts,
    int CardEntries,
    int Leaves,
    int OverBudget,
    string? OtherBudgetYear)
{
    public bool IsGroup => Children.Count > 0;
    public bool HasDetail => Lines.Count > 0 || StoreOrders > 0 || CardEntries > 0;
}

/// <summary>/Finance/Spending for <paramref name="Year"/>. <paramref name="BudgetYearId"/> is the year's budget year, null
/// when there is none to read. <paramref name="UnmatchedCount"/> is null when the purchase documents could not be
/// read.</summary>
internal sealed record SpendingVm(
    int Year,
    IReadOnlyList<int> Years,
    Guid? BudgetYearId,
    IReadOnlyList<SpendingRow> Rows,
    SpendingFigures Total,
    int OverBudget,
    bool LedgerRead,
    bool ActualRead,
    bool StoreRead,
    bool CommittedRead,
    int? UnmatchedCount);
