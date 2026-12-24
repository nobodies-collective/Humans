using Humans.Audit.Contracts;
using Humans.Base.Interfaces;
using Humans.Consent.Data;
using Humans.Consent.Domain;
using NodaTime;

namespace Humans.Consent.Services;

/// <summary>The Admin-only hold list. Everyone else only learns that a name matches it, never what is on it.</summary>
internal sealed class HoldListService(
    IHoldNameRepository repo,
    ConsentCaller caller,
    IAuditLogService auditLog,
    IClock clock) : IApplicationService
{
    private const string SubjectType = "HoldName";

    public async Task<IReadOnlyList<HoldListEntry>> GetEntriesAsync(CancellationToken ct = default)
    {
        await caller.RequireAdminAsync(ct);
        return
        [
            .. (await repo.GetAllAsync(ct))
                .OrderBy(h => h.Name, StringComparer.OrdinalIgnoreCase)
                .Select(h => new HoldListEntry(h.Id, h.Name, h.Note, h.AddedAt)),
        ];
    }

    /// <summary>No role check: the screen gives a yes or no per name and holds the entries privately.</summary>
    public async Task<NameScreen> GetScreenAsync(CancellationToken ct = default) =>
        new((await repo.GetAllAsync(ct)).Select(h => h.Name));

    public async Task AddAsync(string name, string? note, CancellationToken ct = default) =>
        await AddAsync(Guid.NewGuid(), name, note, await caller.RequireAdminAsync(ct), ct);

    internal async Task AddAsync(Guid id, string name, string? note, Guid actorUserId, CancellationToken ct)
    {
        await caller.RequireAdminAsync(actorUserId, ct);
        await repo.AddAsync(new HoldName
        {
            Id = id,
            Name = name.Trim(),
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            AddedAt = clock.GetCurrentInstant(),
        }, ct);

        // The Board reads the audit log and may not see the list, so the name stays out of the entry.
        await auditLog.LogAsync(ConsentAuditActions.HoldNameAdded, SubjectType, id, "Name added to the hold list", actorUserId);
    }

    public async Task<bool> RemoveAsync(Guid id, CancellationToken ct = default) =>
        await RemoveAsync(id, await caller.RequireAdminAsync(ct), ct);

    internal async Task<bool> RemoveAsync(Guid id, Guid actorUserId, CancellationToken ct)
    {
        await caller.RequireAdminAsync(actorUserId, ct);
        if (!await repo.DeleteAsync(id, ct))
            return false;
        await auditLog.LogAsync(ConsentAuditActions.HoldNameRemoved, SubjectType, id, "Name removed from the hold list", actorUserId);
        return true;
    }

    internal async Task<bool> ExistsAsync(Guid id, CancellationToken ct) =>
        (await repo.GetAllAsync(ct)).Any(h => h.Id == id);
}

internal sealed record HoldListEntry(Guid Id, string Name, string? Note, Instant AddedAt);
