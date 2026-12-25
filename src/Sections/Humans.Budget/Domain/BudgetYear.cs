using NodaTime;
using Humans.Budget.Contracts;

namespace Humans.Budget.Domain;

internal sealed class BudgetYear
{
    public Guid Id { get; init; }

    /// <summary>The year's own label and name, from before it took both from its event. Never written.</summary>
    public string? Year { get; init; }

    /// <inheritdoc cref="Year"/>
    public string? Name { get; init; }

    /// <summary>Whose ticket orders count toward this year. Null only on a year made before the link existed.</summary>
    public Guid? EventSettingsId { get; set; }

    /// <summary>The typed id <see cref="EventSettingsId"/> replaced; only the handover's SQL still reads the column.</summary>
    public string? PlatformEventId { get; set; }

    public BudgetYearStatus Status { get; set; } = BudgetYearStatus.Draft;
    public Instant CreatedAt { get; init; }
    public Instant UpdatedAt { get; set; }
    public bool IsArchived { get; set; }
    public Instant? ArchivedAt { get; set; }
    public ICollection<BudgetGroup> Groups { get; } = new List<BudgetGroup>();
}
