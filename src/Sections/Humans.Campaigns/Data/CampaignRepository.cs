using Microsoft.EntityFrameworkCore;
using Humans.Base.Enums;
using NodaTime;
using Humans.Base.Data;
using Humans.Campaigns.Domain;

namespace Humans.Campaigns.Data;

internal sealed class CampaignRepository(IDbContextFactory<CampaignsDbContext> factory) : SectionRepository<CampaignsDbContext>(factory), ICampaignRepository
{
    public Task<Campaign?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        RunAsync(ctx => ctx.Campaigns
            .Include(c => c.Codes)
            .Include(c => c.Grants).ThenInclude(g => g.Code)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.Id == id, ct), ct);

    public Task<Campaign?> FindForMutationAsync(Guid id, CancellationToken ct = default) =>
        RunAsync(ctx => ctx.Campaigns
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, ct), ct);

    public Task<Campaign?> FindForMutationWithCodesAsync(Guid id, CancellationToken ct = default) =>
        RunAsync(ctx => ctx.Campaigns
            .AsNoTracking()
            .Include(c => c.Codes)
            .FirstOrDefaultAsync(c => c.Id == id, ct), ct);

    public Task<List<Campaign>> GetAllAsync(CancellationToken ct = default) =>
        RunAsync(ctx => ctx.Campaigns
            .Include(c => c.Codes)
            .Include(c => c.Grants)
            .AsSplitQuery()
            .ToListAsync(ct), ct);

    public async Task<IReadOnlyList<CampaignCodeTrackingSummaryRow>> GetCodeTrackingSummariesAsync(
        CancellationToken ct = default) =>
        await RunAsync(ctx => ctx.Campaigns
            .AsNoTracking()
            .Where(c => c.Status == CampaignStatus.Active || c.Status == CampaignStatus.Completed)
            .Select(c => new CampaignCodeTrackingSummaryRow(c.Id, c.Title, c.CreatedAt))
            .ToListAsync(ct), ct);

    public async Task<IReadOnlyList<CampaignCodeTrackingGrantRow>> GetCodeTrackingGrantRowsAsync(
        CancellationToken ct = default) =>
        await RunAsync(ctx => ctx.CampaignGrants
            .AsNoTracking()
            .Where(g => g.Campaign.Status == CampaignStatus.Active
                || g.Campaign.Status == CampaignStatus.Completed)
            .Select(g => new CampaignCodeTrackingGrantRow(
                g.CampaignId,
                g.Campaign.Title,
                g.UserId,
                g.Code.Code))
            .ToListAsync(ct), ct);

    public Task AddCampaignAsync(Campaign campaign, CancellationToken ct = default) =>
        InsertAsync(campaign, ct);

    public async Task UpdateCampaignAsync(Campaign campaign, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        ctx.Attach(campaign);
        ctx.Entry(campaign).State = EntityState.Modified;
        await ctx.SaveChangesAsync(ct);
    }

    public async Task AddCampaignCodesAsync(IReadOnlyList<CampaignCode> codes, CancellationToken ct = default)
    {
        if (codes.Count == 0)
            return;

        await using var ctx = await CreateDbContextAsync(ct);
        ctx.CampaignCodes.AddRange(codes);
        await ctx.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CampaignCode>> GetAvailableCodesAsync(
        Guid campaignId, int limit, CancellationToken ct = default) =>
        await RunAsync(ctx => ctx.CampaignCodes
            .Where(c => c.CampaignId == campaignId
                && c.SpentAt == null && !ctx.CampaignGrants.Any(g => g.CampaignCodeId == c.Id))
            .OrderBy(c => c.ImportOrder) // arch:db-sort-ok top-N available-code allocation selector (Take)
            .Take(limit)
            .ToListAsync(ct), ct);

    public Task<int> CountAvailableCodesAsync(Guid campaignId, CancellationToken ct = default) =>
        RunAsync(ctx => ctx.CampaignCodes
            .Where(c => c.CampaignId == campaignId
                && c.SpentAt == null && !ctx.CampaignGrants.Any(g => g.CampaignCodeId == c.Id))
            .CountAsync(ct), ct);

    public async Task<IReadOnlyList<CampaignGrant>> GetGrantsForUserAsync(
        Guid userId, CancellationToken ct = default) =>
        await RunAsync(ctx => ctx.CampaignGrants
            .AsNoTracking()
            .Include(g => g.Campaign)
            .Include(g => g.Code)
            .Where(g => g.UserId == userId
                && (g.Campaign.Status == CampaignStatus.Active || g.Campaign.Status == CampaignStatus.Completed))
            .ToListAsync(ct), ct);

    public async Task<IReadOnlyList<CampaignGrant>> GetAllGrantsForUserAsync(
        Guid userId, CancellationToken ct = default) =>
        await RunAsync(ctx => ctx.CampaignGrants
            .AsNoTracking()
            .Include(g => g.Campaign)
            .Include(g => g.Code)
            .Where(g => g.UserId == userId)
            .ToListAsync(ct), ct);

    public Task<GrantWithSendContext?> GetGrantForResendAsync(
        Guid grantId, CancellationToken ct = default) =>
        RunAsync(ctx => ctx.CampaignGrants
            .AsNoTracking()
            .Where(g => g.Id == grantId)
            .Select(g => new GrantWithSendContext(
                g.UserId,
                g.CampaignId,
                g.Campaign.Title,
                g.Code.Code,
                g.Campaign.EmailSubject,
                g.Campaign.EmailBodyTemplate,
                g.Campaign.ReplyToAddress,
                g.Campaign.Status))
            .FirstOrDefaultAsync(ct), ct);

    public Task<Guid?> GetCampaignIdForGrantAsync(
        Guid grantId, CancellationToken ct = default) =>
        RunAsync(ctx => ctx.CampaignGrants
            .AsNoTracking()
            .Where(g => g.Id == grantId)
            .Select(g => (Guid?)g.CampaignId)
            .FirstOrDefaultAsync(ct), ct);

    public async Task<HashSet<Guid>> GetAlreadyGrantedUserIdsAsync(
        Guid campaignId, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        var list = await ctx.CampaignGrants
            .AsNoTracking()
            .Where(g => g.CampaignId == campaignId)
            .Select(g => g.UserId)
            .Distinct()
            .ToListAsync(ct);
        return [.. list];
    }

    public Task AddGrantAsync(CampaignGrant grant, CancellationToken ct = default) =>
        InsertAsync(grant, ct);

    public async Task<IReadOnlyList<GrantExportRow>> GetGrantsForUserExportAsync(
        Guid userId, CancellationToken ct = default) =>
        await RunAsync(ctx => ctx.CampaignGrants
            .AsNoTracking()
            .Where(cg => cg.UserId == userId)
            .Select(cg => new GrantExportRow(
                cg.Campaign.Title,
                cg.Code.Code,
                cg.AssignedAt,
                cg.RedeemedAt,
                EF.Property<EmailOutboxStatus?>(cg, "LatestEmailStatus")))
            .ToListAsync(ct), ct);

    public async Task<int> DeleteGrantsForUserAsync(Guid userId, Instant deletedAt, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);

        var rows = await ctx.CampaignGrants
            .Include(g => g.Code)
            .Where(g => g.UserId == userId)
            .ToListAsync(ct);
        if (rows.Count == 0) return 0;

        foreach (var row in rows)
            row.Code.SpentAt = deletedAt;
        ctx.CampaignGrants.RemoveRange(rows);
        await ctx.SaveChangesAsync(ct);
        return rows.Count;
    }

    public async Task ReassignGrantsToUserAsync(
        Guid sourceUserId, Guid targetUserId, Instant updatedAt,
        CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);

        var sourceRows = await ctx.CampaignGrants
            .Include(g => g.Code)
            .Where(g => g.UserId == sourceUserId)
            .ToListAsync(ct);

        var targetCampaignIds = await ctx.CampaignGrants
            .Where(g => g.UserId == targetUserId)
            .Select(g => g.CampaignId)
            .ToListAsync(ct);
        var targetCampaignIdSet = new HashSet<Guid>(targetCampaignIds);

        foreach (var src in sourceRows)
        {
            if (targetCampaignIdSet.Contains(src.CampaignId))
            {
                src.Code.SpentAt = updatedAt;
                ctx.CampaignGrants.Remove(src);
            }
            else
            {
                src.UserId = targetUserId;
                // Track it so a second source row on the same campaign also drops.
                targetCampaignIdSet.Add(src.CampaignId);
            }
        }

        await ctx.SaveChangesAsync(ct);
    }
}
