using Humans.Base.Authorization;

namespace Humans.Camps.Authorization;

/// <summary>A camp's season as an owner kind: it has the roles a camp fills for one event.</summary>
internal static class CampSeasonOwner
{
    public const string Kind = "CampSeason";

    public static Owner Of(Guid campSeasonId) => new(Kind, campSeasonId);
}
