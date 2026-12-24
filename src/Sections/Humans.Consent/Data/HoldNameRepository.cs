using Humans.Base.Data;
using Humans.Consent.Domain;
using Microsoft.EntityFrameworkCore;

namespace Humans.Consent.Data;

internal sealed class HoldNameRepository(IDbContextFactory<LegalDbContext> factory)
    : SectionRepository<LegalDbContext>(factory), IHoldNameRepository
{
    public async Task<IReadOnlyList<HoldName>> GetAllAsync(CancellationToken ct = default) =>
        await RunAsync(ctx => ctx.HoldNames.AsNoTracking().ToListAsync(ct), ct);

    public async Task AddAsync(HoldName entry, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        ctx.HoldNames.Add(entry);
        await ctx.SaveChangesAsync(ct);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        var entry = await ctx.HoldNames.SingleOrDefaultAsync(h => h.Id == id, ct);
        if (entry is null)
            return false;
        ctx.HoldNames.Remove(entry);
        await ctx.SaveChangesAsync(ct);
        return true;
    }
}
