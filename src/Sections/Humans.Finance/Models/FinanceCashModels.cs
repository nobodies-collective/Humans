using NodaTime;

namespace Humans.Finance.Models;

internal enum FinanceCashKind { Bank, Pleo, Stripe, Uncompared }

/// <summary>One thing that moved money and Holded does not hold yet, on one cash account. <paramref name="Ref"/>
/// names the thing: a transfer, a purchase document or a camp order.</summary>
internal sealed record FinanceStillToBook(
    FinanceTodoKind Kind, int AccountNum, decimal Amount, string? Ref = null, bool Ready = false);

/// <summary>A cash account: <c>Holded + StillToBook + Unexplained = Really</c>, from the association's side. A null
/// figure could not be read and <paramref name="Unknown"/> says why. <paramref name="UnexplainedLines"/> and
/// <paramref name="UnexplainedSince"/> describe the bank account's lines nobody can name;
/// <paramref name="InReview"/> the camp orders whose half-booked invoice leaves money in the unexplained figure;
/// <paramref name="MaybePaid"/> the supplier documents an unexplained line may already have paid.</summary>
internal sealed record FinanceCashRow(
    int AccountNum,
    string Name,
    FinanceCashKind Kind,
    decimal Holded,
    decimal? StillToBook,
    decimal? Unexplained,
    decimal? Really,
    IReadOnlyList<FinanceStillToBook> Items,
    string? Unknown = null,
    int UnexplainedLines = 0,
    LocalDate? UnexplainedSince = null,
    IReadOnlyList<Guid>? InReview = null,
    IReadOnlyList<string>? MaybePaid = null)
{
    public IReadOnlyList<Guid> OrdersInReview => InReview ?? [];

    public string ResearchUrl => Kind switch
    {
        FinanceCashKind.Bank => "/Finance/SupplierRecon",
        FinanceCashKind.Pleo => "/Finance/Pleo",
        _ => "/Finance/StripeRecon",
    };
}

/// <summary>A total is null as soon as one row's figure is: unknown, never zero.</summary>
internal sealed record FinanceCashTable(IReadOnlyList<FinanceCashRow> Rows)
{
    public decimal Holded => Rows.Sum(r => r.Holded);
    public decimal? StillToBook => Total(r => r.StillToBook);
    public decimal? Unexplained => Total(r => r.Unexplained);
    public decimal? Really => Total(r => r.Really);
    public IEnumerable<FinanceStillToBook> Items => Rows.SelectMany(r => r.Items);

    private decimal? Total(Func<FinanceCashRow, decimal?> figure) =>
        Rows.Any(r => figure(r) is null) ? null : Rows.Sum(r => figure(r)!.Value);
}
