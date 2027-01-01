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

    public async Task AddAsync(Role role, IReadOnlyList<RoleTextVersion> versions, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        db.Roles.Add(role);
        db.RoleTextVersions.AddRange(versions);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Role role, IReadOnlyList<RoleTextVersion> versions, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        db.Entry(role).State = EntityState.Modified;
        db.RoleTextVersions.AddRange(versions);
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
        Guid userId, IReadOnlyCollection<Guid> roleIds, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        var rows = await db.RoleAssignments
            .Where(a => a.UserId == userId && roleIds.Contains(a.RoleId))
            .ToListAsync(ct);
        db.RoleAssignments.RemoveRange(rows);
        await db.SaveChangesAsync(ct);
        return [.. rows.Select(a => a.RoleId)];
    }

    public async Task<bool> SetLastDayAsync(
        Guid roleId, Guid userId, LocalDate? lastDay, IReadOnlyList<RoleTextVersion> versions, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        var row = await db.RoleAssignments.FirstOrDefaultAsync(a => a.RoleId == roleId && a.UserId == userId, ct);
        if (row is null)
            return false;
        row.LastDay = lastDay;
        await TakeAsync(db, versions, ct);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task SaveTextAsync(IReadOnlyList<RoleTextVersion> versions, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        await TakeAsync(db, versions, ct);
        await db.SaveChangesAsync(ct);
    }

    private static async Task TakeAsync(RolesDbContext db, IReadOnlyList<RoleTextVersion> versions, CancellationToken ct)
    {
        if (versions.Count == 0)
            return;
        var newest = versions[^1];
        (await db.Roles.SingleAsync(r => r.Id == newest.RoleId, ct)).Take(newest);
        db.RoleTextVersions.AddRange(versions);
    }

    public async Task<IReadOnlyList<RoleTextVersion>> GetTextVersionsAsync(Guid roleId, CancellationToken ct = default) =>
        await RunAsync(db => db.RoleTextVersions.AsNoTracking()
            .Where(v => v.RoleId == roleId).ToListAsync(ct), ct);

    public async Task<IReadOnlyList<RoleTextVersion>> GetTextVersionsByAsync(Guid userId, CancellationToken ct = default) =>
        await RunAsync(db => db.RoleTextVersions.AsNoTracking()
            .Where(v => v.SavedByUserId == userId).ToListAsync(ct), ct);

    public async Task EraseUserAsync(Guid userId, CancellationToken ct = default)
    {
        await using var db = await CreateDbContextAsync(ct);
        db.RoleAssignments.RemoveRange(await db.RoleAssignments.Where(a => a.UserId == userId).ToListAsync(ct));
        foreach (var version in await db.RoleTextVersions.Where(v => v.SavedByUserId == userId).ToListAsync(ct))
            version.SavedByUserId = null;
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

        foreach (var version in await db.RoleTextVersions.Where(v => v.SavedByUserId == fromUserId).ToListAsync(ct))
            version.SavedByUserId = toUserId;

        await db.SaveChangesAsync(ct);
        return rows.Count(r => r.UserId == toUserId);
    }
}
