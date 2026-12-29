using NodaTime;

namespace Humans.Finance.Models;

/// <summary>/Finance. Amounts are from the association's side: plus is money in, minus is money out. A null card could
/// not be computed and says why in its own reason.</summary>
internal sealed record FinanceOverviewVm(
    Instant? LedgerSyncedAt,
    FinanceCashTable? Cash,
    FinanceLedgerCardsVm? Ledger,
    FinanceOwedVm Owed,
    int NeedCount,
    int BreakCount,
    FinanceBudgetVm? Budget,
    FinanceRunwayVm? Runway,
    FinanceIncomeVm? Income,
    decimal ReceivedNotBooked = 0m,
    int UnreadCount = 0)
{
    /// <summary>What Holded says others owe us, less what has arrived and waits to be booked.</summary>
    public decimal? OwedToUs => Ledger is { } l ? l.ReceivablesTotal - ReceivedNotBooked : null;

    /// <summary>Cash really there plus what others owe us, less what we owe. Null until every part is known.</summary>
    public decimal? NetPosition => Cash?.Really is { } cash && OwedToUs is { } due && Owed.Total is { } owed
        ? cash + due - owed
        : null;
}

/// <summary>Everything read straight off the ledger mirror's balances.</summary>
internal sealed record FinanceLedgerCardsVm(
    IReadOnlyList<FinanceAccountLineVm> Banks,
    IReadOnlyList<FinanceAccountLineVm> Stripe,
    IReadOnlyList<FinanceAccountLineVm> Receivables,
    decimal TaxesOwed,
    IReadOnlyList<FinanceTaxFilingVm> TaxFilings)
{
    public IReadOnlyList<FinanceAccountLineVm> CashAccounts =>
        [.. Banks.OrderBy(a => a.AccountNum), .. Stripe.OrderBy(a => a.AccountNum)];
    public decimal ReceivablesTotal => Receivables.Sum(a => a.Amount);

    /// <summary>When the Pleo mirror read the wallet. Null when it never has.</summary>
    public Instant? PleoReadAt => Banks.Select(a => a.Source?.ReadAt).FirstOrDefault(r => r is not null);

    /// <summary>The oldest read among the linked Stripe accounts. Null when none has a mirrored balance.</summary>
    public Instant? StripeReadAt => Stripe.Select(a => a.Source?.ReadAt).Where(r => r is not null).Min();
}

/// <summary><see cref="Amount"/> is Holded's ledger balance. <see cref="Source"/> is set on an account whose provider
/// reports its own balance.</summary>
internal sealed record FinanceAccountLineVm(
    int AccountNum, string Name, decimal Amount, FinanceAccountSourceVm? Source = null);

/// <summary>The provider's own balance from its mirror and the page that reconciles the two. <see cref="Balance"/> is
/// null when unknown, and <see cref="Unknown"/> then says why. <see cref="Pending"/> is the part of the balance not
/// available yet, where the provider reports one; <see cref="ReadAt"/> is when the mirror read it.</summary>
internal sealed record FinanceAccountSourceVm(
    decimal? Balance, string ReconcileUrl, string? Unknown = null, Instant? ReadAt = null, decimal? Pending = null);

/// <summary>A quarterly return. <see cref="IsComplete"/> false: the quarter is still running, so the amount is so
/// far.</summary>
internal sealed record FinanceTaxFilingVm(string Model, string Name, int Year, int Quarter, LocalDate DueDate,
    decimal Amount, bool IsComplete);

/// <summary>What we still owe, as positive figures: creditor accounts (40000000-41999999) less what the bank has paid
/// and Holded does not hold (<paramref name="PaidMembers"/>, <paramref name="PaidSuppliers"/>), plus the 475 tax
/// accounts. <see cref="Total"/> is null when any part is unknown.</summary>
internal sealed record FinanceOwedVm(
    decimal Members,
    decimal PaidMembers,
    decimal Suppliers,
    decimal PaidSuppliers,
    decimal? Taxes,
    bool PaidKnown,
    string? Unavailable = null)
{
    public decimal? Total => Unavailable is null && PaidKnown && Taxes is { } t ? Members + Suppliers + t : null;
}

/// <summary>Expense categories of the active year only; actuals are the attributed Holded documents.</summary>
internal sealed record FinanceBudgetVm(
    Guid YearId,
    string YearName,
    decimal Planned,
    decimal Spent,
    IReadOnlyList<FinanceOverBudgetVm> OverBudget)
{
    public int SpentPercent => Planned > 0m ? (int)Math.Round(Spent / Planned * 100m) : 0;
}

internal sealed record FinanceOverBudgetVm(string Name, decimal Over);

/// <summary>From the cash-flow plan. <see cref="FundsRunOut"/> is the period label, null when the plan never runs
/// out.</summary>
internal sealed record FinanceRunwayVm(decimal ThisMonth, decimal NextMonth, string? FundsRunOut);

internal sealed record FinanceIncomeVm(decimal TicketSalesPaid, decimal TicketingTarget, decimal BudgetedIncome);
