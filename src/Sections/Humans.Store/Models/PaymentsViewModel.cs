using Humans.Store.Services.Dtos;

namespace Humans.Store.Models;

internal enum PaymentsView
{
    /// <summary>Payments and refunds. Checkouts nobody paid are left out: no money moved.</summary>
    All,
    Payments,
    Refunds,
    Unpaid,
}

internal sealed record PaymentsViewModel(StripeReconciliationReport Report, PaymentsView Show)
{
    public IReadOnlyList<StripeReconciliationRow> NeedsReview { get; } = Newest(Report.Rows.Where(r => r.RequiresReview));

    public IReadOnlyList<StripeReconciliationRow> Rows { get; } = Newest(Report.Rows.Where(r =>
        r.Status == StripeReconciliationStatus.Unpaid ? Show == PaymentsView.Unpaid : Show switch
        {
            PaymentsView.All => true,
            PaymentsView.Payments => !r.IsRefund,
            PaymentsView.Refunds => r.IsRefund,
            _ => false,
        }));

    public IReadOnlyList<StripeReconciliationRow> Paid { get; } = [.. Report.Rows.Where(r => r.MovedInStripe && !r.IsRefund)];
    public IReadOnlyList<StripeReconciliationRow> Refunded { get; } = [.. Report.Rows.Where(r => r.MovedInStripe && r.IsRefund)];

    private static List<StripeReconciliationRow> Newest(IEnumerable<StripeReconciliationRow> rows) =>
        [.. rows.OrderByDescending(r => r.CreatedAt)];
}
