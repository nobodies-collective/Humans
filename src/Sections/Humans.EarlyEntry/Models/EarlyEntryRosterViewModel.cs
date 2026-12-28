using Humans.EarlyEntry.Contracts;
using NodaTime;

namespace Humans.EarlyEntry.Models;

internal sealed record EarlyEntryRosterRowVm(
    Guid UserId,
    string LegalName,
    LocalDate EarliestEntryDate,
    IReadOnlyList<string> Sources,
    bool HasMultiple);

/// <summary>What a roster row needs a look at, shown with <c>&lt;status-badge&gt;</c>.</summary>
internal enum EarlyEntryFlag
{
    MultipleSources,
}

/// <summary>The roster page and its download: the filters asked for, and what matches them.</summary>
internal sealed record EarlyEntryRosterPageVm(
    LocalDate? From,
    LocalDate? To,
    EarlyEntrySourceKind? Kind,
    string? Group,
    IReadOnlyList<string> GroupNames,
    IReadOnlyList<EarlyEntryArrivalDay> Days,
    IReadOnlyList<EarlyEntryRosterRowVm> Rows)
{
    public bool HasDateRange => From is not null || To is not null;

    public bool HasSourceFilter => Kind is not null || Group is not null;

    public bool IsFiltered => HasDateRange || HasSourceFilter;
}
