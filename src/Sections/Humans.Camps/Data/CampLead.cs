namespace Humans.Camps.Data;

/// <summary>A human who leads a camp.</summary>
internal sealed record CampLead(Guid CampId, Guid UserId);
