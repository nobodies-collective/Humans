using NodaTime;

namespace Humans.Consent.Domain;

/// <summary>The model's last answer about one person's legal name. It counts only while the name is still the same.</summary>
internal sealed class NameCheck
{
    internal const int MaxNameLength = 600;
    internal const int MaxReasonLength = 200;

    public Guid UserId { get; init; }

    /// <summary>The name as it was sent.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Why the name deserves a second look; null when the model saw nothing odd.</summary>
    public string? Reason { get; set; }

    public Instant CheckedAt { get; set; }
}
