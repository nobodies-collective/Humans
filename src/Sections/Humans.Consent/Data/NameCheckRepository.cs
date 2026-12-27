using Humans.Base.Data;
using Humans.Consent.Domain;
using Microsoft.EntityFrameworkCore;

namespace Humans.Consent.Data;

internal sealed class NameCheckRepository(IDbContextFactory<LegalDbContext> factory)
    : SectionRepository<LegalDbContext>(factory), INameCheckRepository
{
    public async Task<IReadOnlyList<NameCheck>> GetAllAsync(CancellationToken ct = default) =>
        await RunAsync(ctx => ctx.NameChecks.AsNoTracking().ToListAsync(ct), ct);

    public async Task<IReadOnlyList<NameCheck>> GetByUserIdsAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        return await ctx.NameChecks.AsNoTracking().Where(c => userIds.Contains(c.UserId)).ToListAsync(ct);
    }

    public async Task SaveAsync(IReadOnlyCollection<NameCheck> checks, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        var ids = checks.Select(c => c.UserId).ToList();
        var stored = await ctx.NameChecks.Where(c => ids.Contains(c.UserId)).ToDictionaryAsync(c => c.UserId, ct);
        foreach (var check in checks)
        {
            if (!stored.TryGetValue(check.UserId, out var row))
            {
                ctx.NameChecks.Add(check);
                continue;
            }
            row.Name = check.Name;
            row.Reason = check.Reason;
            row.CheckedAt = check.CheckedAt;
        }
        await ctx.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid userId, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        var row = await ctx.NameChecks.SingleOrDefaultAsync(c => c.UserId == userId, ct);
        if (row is null)
            return;
        ctx.NameChecks.Remove(row);
        await ctx.SaveChangesAsync(ct);
    }
}
