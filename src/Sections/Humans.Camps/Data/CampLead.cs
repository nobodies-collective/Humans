namespace Humans.Camps.Data;

/// <summary>A human who leads a camp.</summary>
internal sealed record CampLead(Guid CampId, Guid UserId)
{
    /// <summary>Set while the lead is still held on a season, until the <c>camps.move-leads</c> handover has run.</summary>
    public Guid? SeasonAssignmentId { get; init; }
}
