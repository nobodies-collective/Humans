using Humans.Roles.Data;
using Humans.Roles.Domain;
using Microsoft.Extensions.Localization;
using NodaTime;

namespace Humans.Roles.Services;

/// <summary>What the signed-in person may read and change on a role beyond what everyone sees.</summary>
/// <param name="CanReadRunBook">False hides the run book and the last days altogether.</param>
/// <param name="CanEditRunBook">They hold the role or manage it.</param>
/// <param name="CanEditDescription">They hold the role or fill it.</param>
/// <param name="RunBook">Markdown; null when nobody wrote one, or they may not read it.</param>
/// <param name="RunBookUpdatedAt">When it was last saved.</param>
/// <param name="LastDays">The holders stepping down, with their last day.</param>
internal sealed record RoleTextsView(
    bool CanReadRunBook,
    bool CanEditRunBook,
    bool CanEditDescription,
    string? RunBook,
    Instant? RunBookUpdatedAt,
    IReadOnlyDictionary<Guid, LocalDate> LastDays)
{
    public static readonly RoleTextsView Nothing = new(false, false, false, null, null, new Dictionary<Guid, LocalDate>());

    public bool CanEdit(RoleText kind) => kind == RoleText.RunBook ? CanEditRunBook : CanEditDescription;

    /// <summary>The description's: also for whoever manages the roles but not this one, since they are told of a change.</summary>
    public bool CanReadHistory(RoleText kind) => kind == RoleText.RunBook ? CanReadRunBook : CanEditRunBook;
}

/// <summary>The rules every save of a role's text shares.</summary>
internal static class RoleTexts
{
    /// <summary>Team roles only: camps keep theirs as they are.</summary>
    public static bool AreKeptFor(string ownerKind) => string.Equals(ownerKind, "Team", StringComparison.Ordinal);

    public static int MaxLength(RoleText kind) => kind == RoleText.RunBook ? Role.RunBookMaxLength : Role.DescriptionMaxLength;

    /// <summary>The questions an empty run book starts from, in the reader's language.</summary>
    public static string RunBookOutline(IStringLocalizer<RolesResource> localizer) =>
        string.Join("\n\n\n", new[] { "InProgress", "WhereThingsAre", "WhoToTalkTo", "WishIdKnown" }
            .Select(question => $"## {localizer[$"Roles_RunBook_{question}"].Value}"));

    /// <summary>Null when nothing was written: blank, or the outline as it was offered.</summary>
    public static string? Clean(RoleText kind, string? text, IStringLocalizer<RolesResource> localizer)
    {
        var clean = Normalize(text);
        return kind == RoleText.RunBook && string.Equals(clean, RunBookOutline(localizer), StringComparison.Ordinal) ? null : clean;
    }

    /// <summary>
    /// The versions to store for this change, oldest first; empty when it changes nothing. A text older than its history
    /// becomes the first version, so the first edit doesn't lose it.
    /// </summary>
    public static async Task<IReadOnlyList<RoleTextVersion>> ChangeAsync(
        IRoleRepository repository, Role role, RoleText kind, string? text, Guid savedBy, Instant now, CancellationToken ct)
    {
        var current = kind == RoleText.RunBook ? role.RunBook : role.Description;
        if (string.Equals(Normalize(current), Normalize(text), StringComparison.Ordinal))
            return [];

        var change = NewVersion(text, savedBy, now);
        var hasHistory = (await repository.GetTextVersionsAsync(role.Id, ct)).Any(v => v.Kind == kind);
        return current is null || hasHistory ? [change] : [NewVersion(current, null, role.UpdatedAt), change];

        RoleTextVersion NewVersion(string? saved, Guid? by, Instant at) =>
            new() { Id = Guid.NewGuid(), RoleId = role.Id, Kind = kind, Text = string.IsNullOrWhiteSpace(saved) ? null : saved, SavedByUserId = by, SavedAt = at };
    }

    private static string? Normalize(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.ReplaceLineEndings("\n").Trim();
}
