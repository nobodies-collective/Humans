using Humans.Base.Data;
using Humans.Roles.Domain;
using Microsoft.EntityFrameworkCore;
using NodaTime;
using Npgsql;

namespace Humans.Roles.Data;

internal sealed class RoleRepository(
    IDbContextFactory<RolesDbContext> factory,
    ILogger<RoleRepository> logger) : SectionRepository<RolesDbContext>(factory), IRoleRepository
{
    public async Task<IReadOnlyList<Role>> GetAllAsync(CancellationToken ct = default) =>
        await RunAsync(db => db.Roles.AsNoTracking().Include(r => r.Assignments).ToListAsync(ct), ct);

    public Task AddAsync(Role role, CancellationToken ct = default) =>
        InsertAsync(role, ct);

    public async Task UpdateAsync(Role role, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        db.Entry(role).State = EntityState.Modified;
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> SaveWithAssignmentsAsync(
        Role role, bool isNew, IReadOnlyList<RoleAssignment> added, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        if (isNew)
            db.Roles.Add(role);
        else
            db.Entry(role).State = EntityState.Modified;
        db.RoleAssignments.AddRange(added);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg)
        {
            logger.LogWarning("Saving role {RoleId} hit unique constraint {Constraint}: {Reason}", role.Id, pg.ConstraintName, pg.MessageText);
            return false;
        }
    }

    public async Task<bool> DeleteAsync(Guid roleId, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        return await db.Roles.Where(r => r.Id == roleId).ExecuteDeleteAsync(ct) > 0;
    }

    public async Task<bool> AddAssignmentAsync(RoleAssignment assignment, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        db.RoleAssignments.Add(assignment);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg)
        {
            logger.LogWarning("Assigning user {UserId} to role {RoleId} hit unique constraint {Constraint}: {Reason}",
                assignment.UserId, assignment.RoleId, pg.ConstraintName, pg.MessageText);
            return false;
        }
    }

    public async Task<IReadOnlyList<Guid>> RemoveAssignmentsAsync(
        Guid userId, IReadOnlyCollection<Guid> roleIds, Instant now, IReadOnlyList<RoleStepDown> opened, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        var rows = await db.RoleAssignments
            .Where(a => a.UserId == userId && roleIds.Contains(a.RoleId))
            .ToListAsync(ct);
        var stepDowns = await db.RoleStepDowns
            .Where(h => h.UserId == userId && h.FreedAt == null && roleIds.Contains(h.RoleId))
            .ToListAsync(ct);
        db.RoleAssignments.RemoveRange(rows);
        foreach (var stepDown in stepDowns)
            stepDown.FreedAt = now;
        db.RoleStepDowns.AddRange(opened);
        await db.SaveChangesAsync(ct);
        return [.. rows.Select(a => a.RoleId)];
    }

    public async Task EraseUserAsync(Guid userId, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        db.RoleAssignments.RemoveRange(await db.RoleAssignments.Where(a => a.UserId == userId).ToListAsync(ct));
        db.RoleStepDowns.RemoveRange(await db.RoleStepDowns.Where(h => h.UserId == userId).ToListAsync(ct));
        foreach (var stepDown in await db.RoleStepDowns.Where(h => h.SuggestedUserId == userId && h.UserId != userId).ToListAsync(ct))
            stepDown.SuggestedUserId = null;
        await db.SaveChangesAsync(ct);
    }

    public async Task<int> ReassignUserAsync(Guid fromUserId, Guid toUserId, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        var rows = await db.RoleAssignments.Where(a => a.UserId == fromUserId).ToListAsync(ct);

        var survivorRoleIds = await db.RoleAssignments
            .Where(a => a.UserId == toUserId)
            .Select(a => a.RoleId)
            .ToListAsync(ct);

        foreach (var row in rows)
        {
            if (survivorRoleIds.Contains(row.RoleId))
                db.RoleAssignments.Remove(row);
            else
                row.UserId = toUserId;
        }

        var stepDowns = await db.RoleStepDowns
            .Where(h => h.UserId == fromUserId || h.SuggestedUserId == fromUserId)
            .ToListAsync(ct);
        foreach (var stepDown in stepDowns)
        {
            if (stepDown.SuggestedUserId == fromUserId)
                stepDown.SuggestedUserId = toUserId;
            if (stepDown.UserId != fromUserId)
                continue;
            if (stepDown.FreedAt is null && survivorRoleIds.Contains(stepDown.RoleId))
                db.RoleStepDowns.Remove(stepDown);
            else
                stepDown.UserId = toUserId;
        }

        await db.SaveChangesAsync(ct);
        return rows.Count(r => r.UserId == toUserId);
    }

    public async Task<IReadOnlyList<RoleStepDown>> GetStepDownsAsync(CancellationToken ct = default) =>
        await RunAsync(db => db.RoleStepDowns.AsNoTracking().ToListAsync(ct), ct);

    public Task AddStepDownAsync(RoleStepDown stepDown, CancellationToken ct = default) =>
        InsertAsync(stepDown, ct);

    public async Task UpdateStepDownAsync(RoleStepDown stepDown, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        db.Entry(stepDown).State = EntityState.Modified;
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteStepDownAsync(Guid stepDownId, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        db.RoleStepDowns.RemoveRange(await db.RoleStepDowns.Where(h => h.Id == stepDownId).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
    }
}
