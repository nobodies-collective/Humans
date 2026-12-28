using NodaTime;

namespace Humans.Governance.Domain;

/// <summary>
/// A secret ballot under embargo: every ballot is changeable until close, no read path exposes
/// the tally before close except the audited Admin peek, and no screen ever shows anyone else's
/// ballot. Ballots stay linked to the voter in the database for an emergency look-up only.
/// </summary>
internal sealed class AssemblyVote
{
    public Guid Id { get; init; }

    public GovernanceLocalizedText Title { get; set; } = GovernanceLocalizedText.Empty;

    /// <summary>
    /// Per-culture official text of the motion (Markdown, rendered through the shared
    /// sanitizer). The <see cref="OfficialCulture"/> entry is the binding one.
    /// </summary>
    public GovernanceLocalizedText OfficialText { get; set; } = GovernanceLocalizedText.Empty;

    /// <summary>
    /// The culture whose <see cref="OfficialText"/> is legally binding; every other culture's
    /// text is a translation and is labelled as such.
    /// </summary>
    public string OfficialCulture { get; set; } = string.Empty;

    public string? InfoUrl { get; set; }

    /// <summary>Ballot shape. Immutable once Open.</summary>
    public AssemblyVoteKind Kind { get; set; }

    /// <summary>Majority needed to pass. Immutable once Open.</summary>
    public RequiredMajority RequiredMajority { get; set; }

    /// <summary>Who may cast an indicative ballot. Immutable once Open.</summary>
    public IndicativeAudience IndicativeAudience { get; set; }

    public AssemblyVoteStatus Status { get; set; } = AssemblyVoteStatus.Draft;

    /// <summary>
    /// The assembly date printed in the acta. Copied from <see cref="GeneralAssemblyId"/>'s start,
    /// in the org time zone, whenever the vote or its assembly is saved.
    /// </summary>
    public LocalDate? AssemblyDate { get; set; }

    /// <summary>
    /// The General Assembly whose agenda this vote is an item of. Nullable in the schema only: a
    /// draft without one is refused.
    /// </summary>
    public Guid? GeneralAssemblyId { get; set; }

    /// <summary>Position on the assembly's agenda, ascending.</summary>
    public int? AgendaOrder { get; set; }

    /// <summary>
    /// How many people a RankedChoice vote elects; null means one. An Admin can still change it
    /// while Open (ChangeSeatsAsync, temporary).
    /// </summary>
    public int? Seats { get; set; }

    /// <summary>
    /// The backstop closing time, a week after the assembly starts; fixed once Open and never
    /// announced. Past it the vote is Closed for every purpose, whether or not
    /// <see cref="ClosedAt"/> is stamped yet.
    /// </summary>
    public Instant ClosesAt { get; set; }

    public Instant? OpenedAt { get; set; }

    public Guid? OpenedByUserId { get; set; }

    public Instant? ClosedAt { get; set; }

    /// <summary>The Admin who stopped the vote; null when it lapsed at <see cref="ClosesAt"/>.</summary>
    public Guid? ClosedByUserId { get; set; }

    /// <summary>Required when cancelling; shown on the vote page, in the cancellation email and in the audit entry.</summary>
    public string? CancelReason { get; set; }

    /// <summary>
    /// The tally, computed once at close and never recounted. Who an election elects is worked out
    /// from it on each read.
    /// </summary>
    public string? ResultJson { get; set; }

    /// <summary>
    /// Settable only so an account merge can repoint it at the surviving account, since it is
    /// the same human.
    /// </summary>
    public Guid CreatedByUserId { get; set; }

    public Instant CreatedAt { get; init; }

    public Instant UpdatedAt { get; set; }

    /// <summary>Authored options; RankedChoice only. Aggregate-local navigation.</summary>
    public ICollection<AssemblyVoteOption> Options { get; } = [];

    /// <summary>
    /// True when a ballot may be cast or changed at <paramref name="now"/>. The embargo and the
    /// ballot gate both read this, so a lapsed vote stops accepting ballots on its deadline
    /// rather than when the hourly job gets to it.
    /// </summary>
    public bool AcceptsBallotsAt(Instant now) =>
        Status == AssemblyVoteStatus.Open && now < ClosesAt;
}
