using Humans.Base.Interfaces;
using Humans.Roles.Domain;

namespace Humans.Roles.Services;

/// <summary>
/// A team role's run book and description, with every version. All of it acts as the signed-in person; the writes return
/// null when done, or the refusal to show.
/// </summary>
internal interface IRoleTextService : IApplicationService
{
    Task<RoleTextsView> GetAsync(Guid roleId, CancellationToken ct = default);

    /// <summary>A holder's change of the public description tells whoever coordinates them.</summary>
    Task<string?> SaveAsync(Guid roleId, RoleText kind, string? text, CancellationToken ct = default);

    /// <summary>Newest first, so the first is the current text. Null when they may not read it.</summary>
    Task<IReadOnlyList<RoleTextVersion>?> GetHistoryAsync(Guid roleId, RoleText kind, CancellationToken ct = default);

    /// <summary>Saves an earlier version again, as the newest one.</summary>
    Task<string?> RestoreAsync(Guid roleId, Guid versionId, CancellationToken ct = default);
}
