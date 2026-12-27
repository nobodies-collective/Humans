using NodaTime;

namespace Humans.Camps.Data;

/// <summary>A human who leads a camp. <paramref name="Id"/> names their place in the role, for taking them out of it.</summary>
internal sealed record CampLead(Guid Id, Guid CampId, Guid UserId, Instant AssignedAt);
