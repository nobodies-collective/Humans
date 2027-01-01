using NodaTime;

namespace Humans.Roles.Domain;

/// <summary>Which of a role's texts. Stored by name: never rename one.</summary>
internal enum RoleText
{
    /// <summary>"How this role works": for its holders, whoever manages the roles, and Board.</summary>
    RunBook = 0,

    /// <summary>What everyone who sees the role reads.</summary>
    Description = 1,
}

/// <summary>A role's text as it was saved once. The newest one equals the text on the role.</summary>
internal sealed class RoleTextVersion
{
    public Guid Id { get; init; }

    public Guid RoleId { get; init; }

    public RoleText Kind { get; init; }

    /// <summary>Null when the text was cleared.</summary>
    public string? Text { get; init; }

    /// <summary>Null for a text from before versions were kept, and once the author's account is deleted.</summary>
    public Guid? SavedByUserId { get; set; }

    public Instant SavedAt { get; init; }
}
