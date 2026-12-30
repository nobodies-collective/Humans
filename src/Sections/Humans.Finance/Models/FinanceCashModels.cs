using NodaTime;

namespace Humans.Finance.Models;

internal enum FinanceCashKind { Bank, Pleo, Stripe, Uncompared }

/// <summary>One thing that moved money and Holded does not hold yet, on one cash account. <paramref name="Ref"/>
/// names the thing: a transfer, a purchase document or a camp order. <paramref name="Date"/> is set on a paid supplier
/// bill: its bank line's.</summary>
internal sealed record FinanceStillToBook(
    FinanceTodoKind Kind, int AccountNum, decimal Amount, string? Ref = null, bool Ready = false,
    NodaTime.LocalDate? Date = null);

/// <summary>A bank line that may have paid a supplier document.</summary>
internal sealed record FinanceMaybePaidLine(string DocId, NodaTime.LocalDate Date);

/// <summary>A bank line nobody can name.</summary>
internal sealed record FinanceUnexplainedLine(string MovementId, LocalDate Date);

/// <summary>A cash account: <c>Holded + StillToBook + Unexplained = Really</c>, from the association's side. A null
/// figure could not be read and <paramref name="Unknown"/> says why. <paramref name="Lines"/> are the bank account's
/// lines nobody can name;
/// <paramref name="InReview"/> the camp orders whose half-booked invoice leaves money in the unexplained figure;
/// <paramref name="MaybePaid"/> the supplier documents an unexplained line may already have paid, and
/// <paramref name="MaybeLines"/> which lines, one entry per line and document. <paramref name="Remainder"/> is the
/// part of the bank's unexplained figure that is not among the lines Humans reads.</summary>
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
    IReadOnlyList<FinanceUnexplainedLine>? Lines = null,
    IReadOnlyList<Guid>? InReview = null,
    IReadOnlyList<string>? MaybePaid = null,
    IReadOnlyList<FinanceMaybePaidLine>? MaybeLines = null,
    decimal Remainder = 0m)
{
    public int UnexplainedLines => Lines?.Count ?? 0;

    public LocalDate? UnexplainedSince => Lines is { Count: > 0 } ? Lines.Min(l => l.Date) : null;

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
