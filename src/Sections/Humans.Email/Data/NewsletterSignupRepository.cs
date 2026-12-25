using Humans.Base.Data;
using Humans.Email.Domain;
using Microsoft.EntityFrameworkCore;
using NodaTime;

namespace Humans.Email.Data;

internal sealed class NewsletterSignupRepository(IDbContextFactory<EmailDbContext> factory)
    : SectionRepository<EmailDbContext>(factory), INewsletterSignupRepository
{
    public async Task AddAsync(NewsletterSignup signup, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        ctx.NewsletterSignups.Add(signup);
        await ctx.SaveChangesAsync(ct);
    }

    public async Task<NewsletterSignup?> GetAsync(Guid id, CancellationToken ct = default) =>
        await RunAsync(ctx => ctx.NewsletterSignups.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct), ct);

    public async Task<IReadOnlyList<NewsletterSignup>> GetByUserIdAsync(Guid userId, CancellationToken ct = default) =>
        await RunAsync(ctx => ctx.NewsletterSignups.AsNoTracking().Where(s => s.UserId == userId).ToListAsync(ct), ct);

    public async Task MarkConfirmedAsync(
        Guid id, Instant at, string ipAddress, string userAgent, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        var signup = await ctx.NewsletterSignups.FirstOrDefaultAsync(s => s.Id == id && s.ConfirmedAt == null, ct);
        if (signup is null)
            return;

        signup.ConfirmedAt = at;
        signup.ConfirmIpAddress = ipAddress;
        signup.ConfirmUserAgent = userAgent;
        await ctx.SaveChangesAsync(ct);
    }

    public async Task ReassignAsync(Guid sourceUserId, Guid targetUserId, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        foreach (var signup in await ctx.NewsletterSignups.Where(s => s.UserId == sourceUserId).ToListAsync(ct))
            signup.UserId = targetUserId;
        await ctx.SaveChangesAsync(ct);
    }

    public async Task DeleteAllForUserAsync(Guid userId, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        ctx.NewsletterSignups.RemoveRange(await ctx.NewsletterSignups.Where(s => s.UserId == userId).ToListAsync(ct));
        await ctx.SaveChangesAsync(ct);
    }
}
