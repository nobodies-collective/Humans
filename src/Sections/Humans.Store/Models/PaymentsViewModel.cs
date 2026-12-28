using Humans.Store.Services.Dtos;

namespace Humans.Store.Models;

internal enum PaymentsView
{
    /// <summary>Everything an order could hold. Payouts, fees and checkouts nobody paid have views of their own.</summary>
    All,
    Payments,
    Refunds,
    StripeOnly,
    Unpaid,
}

internal sealed record PaymentsViewModel(StripeReconciliationReport Report, PaymentsView Show)
{
    public IReadOnlyList<StripeReconciliationRow> NeedsReview { get; } = Newest(Report.Rows.Where(r => r.RequiresReview));

    public IReadOnlyList<StripeReconciliationRow> Rows { get; } = Newest(Report.Rows.Where(r => r.Status switch
    {
        StripeReconciliationStatus.Unpaid => Show == PaymentsView.Unpaid,
        StripeReconciliationStatus.StripeOnly => Show == PaymentsView.StripeOnly,
        _ => Show == PaymentsView.All
            || (Show == PaymentsView.Payments && r.Kind == StripeRowKind.Payment)
            || (Show == PaymentsView.Refunds && r.Kind is StripeRowKind.Refund or StripeRowKind.Chargeback),
    }));

    /// <summary>What Stripe took in and sent back, whether or not Humans has it. A bank debit not collected yet is not in.</summary>
    public IReadOnlyList<StripeReconciliationRow> PaidIn { get; } =
        [.. Report.Rows.Where(r => r.Kind == StripeRowKind.Payment && r.Status != StripeReconciliationStatus.Pending && r.StripeAmountEur != 0)];

    public int PendingInCount { get; } =
        Report.Rows.Count(r => r.Kind == StripeRowKind.Payment && r.Status == StripeReconciliationStatus.Pending);

    public IReadOnlyList<StripeReconciliationRow> SentBack { get; } =
        [.. Report.Rows.Where(r => r.Kind is StripeRowKind.Refund or StripeRowKind.Chargeback && r.StripeAmountEur != 0)];

    private static List<StripeReconciliationRow> Newest(IEnumerable<StripeReconciliationRow> rows) =>
        [.. rows.OrderByDescending(r => r.CreatedAt)];
}
