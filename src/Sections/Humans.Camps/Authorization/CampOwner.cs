using Humans.Base.Authorization;

namespace Humans.Camps.Authorization;

/// <summary>Camps as an owner kind for permissions.</summary>
internal static class CampOwner
{
    public const string Kind = "Camp";

    public static Owner Of(Guid campId) => new(Kind, campId);
}
