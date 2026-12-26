using JetBrains.Annotations;

namespace Humans.Camps.Contracts;

/// <summary>One web or social link, stored as JSON on the camp. <see cref="Platform"/> is only ever written there: pages work the platform out from the URL.</summary>
[UsedImplicitly(ImplicitUseKindFlags.Access, ImplicitUseTargetFlags.WithMembers)]
public class CampLink
{
    public string Url { get; set; } = string.Empty;
    public string? Platform { get; set; }
}
