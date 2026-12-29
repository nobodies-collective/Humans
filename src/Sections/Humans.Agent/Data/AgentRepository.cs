using Microsoft.EntityFrameworkCore;
using NodaTime;
using Humans.Base.Data;
using Humans.Agent.Domain;
using Humans.Agent.Models;
using Humans.Agent.Services;

namespace Humans.Agent.Data;

internal sealed class AgentRepository(IDbContextFactory<AgentDbContext> factory, IClock clock)
    : SectionRepository<AgentDbContext>(factory), IAgentRepository
{
    public Task<AgentSettings?> GetSettingsAsync(CancellationToken cancellationToken) =>
        RunAsync(db => db.AgentSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == 1, cancellationToken), cancellationToken);

    public async Task<AgentSettings> UpdateSettingsAsync(
        Action<AgentSettings> mutator, Instant updatedAt, CancellationToken cancellationToken)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var row = await db.AgentSettings.FirstAsync(s => s.Id == 1, cancellationToken);
        mutator(row);
        row.UpdatedAt = updatedAt;
        await db.SaveChangesAsync(cancellationToken);
        return row;
    }

    public Task<AgentConversation?> GetConversationByIdAsync(Guid id, CancellationToken cancellationToken) =>
        RunAsync(db => db.AgentConversations
            .AsNoTracking()
            // arch:db-sort-ok identity-ordered chronological message stream
            .Include(c => c.Messages.OrderBy(m => m.CreatedAt))
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken), cancellationToken);

    public async Task<AgentConversation> CreateConversationAsync(Guid userId, string locale, CancellationToken cancellationToken)
    {
        var now = clock.GetCurrentInstant();
        var conv = new AgentConversation
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Locale = locale,
            StartedAt = now,
            LastMessageAt = now,
            MessageCount = 0,
        };
        await using var db = await CreateDbContextAsync(cancellationToken);
        db.AgentConversations.Add(conv);
        await db.SaveChangesAsync(cancellationToken);
        return conv;
    }

    public async Task AppendMessageAsync(AgentMessage message, CancellationToken cancellationToken)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        db.AgentMessages.Add(message);

        var conv = await db.AgentConversations.FirstAsync(c => c.Id == message.ConversationId, cancellationToken);
        conv.MessageCount += 1;
        conv.LastMessageAt = message.CreatedAt;

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AgentConversation>> ListConversationsForUserAsync(Guid userId, int take, CancellationToken cancellationToken) =>
        await RunAsync(db => db.AgentConversations
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            // arch:db-sort-ok top-N conversation history selector
            .OrderByDescending(c => c.LastMessageAt)
            .Take(take)
            .ToListAsync(cancellationToken), cancellationToken);

    public async Task<IReadOnlyList<AgentConversation>> ListConversationsForUserWithMessagesAsync(Guid userId, CancellationToken cancellationToken) =>
        await RunAsync(db => db.AgentConversations
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            // arch:db-sort-ok identity-ordered chronological message stream
            .Include(c => c.Messages.OrderBy(m => m.CreatedAt))
            // arch:db-sort-ok user conversation history chronology
            .OrderByDescending(c => c.LastMessageAt)
            .ToListAsync(cancellationToken), cancellationToken);

    private static IOrderedQueryable<AgentConversation> QueryAdminConversations(
        AgentDbContext db, bool unansweredOnly, Guid? userId)
    {
        var conversations = db.AgentConversations.AsNoTracking();
        if (userId is { } id) conversations = conversations.Where(c => c.UserId == id);
        if (unansweredOnly) conversations = conversations.Where(c => c.Messages.Any(m => m.Outcome != null));

        // arch:db-sort-ok admin page window over conversation history
        return conversations.OrderByDescending(c => c.LastMessageAt);
    }

    public async Task<IReadOnlyList<AgentConversation>> ListAllConversationsAsync(
        bool unansweredOnly, Guid? userId, int take, int skip,
        CancellationToken cancellationToken) =>
        await RunAsync(db => QueryAdminConversations(db, unansweredOnly, userId)
            .Skip(skip).Take(take)
            .ToListAsync(cancellationToken), cancellationToken);

    public async Task<IReadOnlyList<AgentConversation>> ListAllConversationsWithMessagesAsync(
        bool unansweredOnly, bool handoffsOnly, Guid? userId, int take, int skip,
        CancellationToken cancellationToken)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var ordered = QueryAdminConversations(db, unansweredOnly, userId)
            // arch:db-sort-ok identity-ordered chronological message stream
            .Include(c => c.Messages.OrderBy(m => m.CreatedAt));

        if (!handoffsOnly)
            return await ordered.Skip(skip).Take(take).ToListAsync(cancellationToken);

        // The FetchedDocs value converter blocks SQL translation of the array Contains, so materialize and page in
        // memory: fine at this scale.
        var all = await ordered.ToListAsync(cancellationToken);
        return [.. all
            .Where(c => c.Messages.Any(m => m.HandedOffToFeedbackId != null
                || m.FetchedDocs.Any(AgentToolNames.IsHandoffMarker)))
            .Skip(skip).Take(take)];
    }

    public async Task<int> PurgeConversationsOlderThanAsync(Instant cutoff, CancellationToken cancellationToken)
    {
        // Standard load+remove pattern (vs ExecuteDeleteAsync) — small scale,
        // retention runs once a day, and the in-memory provider used in unit
        // tests doesn't support ExecuteDeleteAsync.
        await using var db = await CreateDbContextAsync(cancellationToken);
        var stale = await db.AgentConversations
            .Where(c => c.LastMessageAt < cutoff)
            .ToListAsync(cancellationToken);
        if (stale.Count == 0) return 0;
        db.AgentConversations.RemoveRange(stale);
        await db.SaveChangesAsync(cancellationToken);
        return stale.Count;
    }

    public async Task<int> DeleteConversationsForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        // Same load+remove pattern as the retention purge — messages cascade with the conversation.
        await using var db = await CreateDbContextAsync(cancellationToken);
        var owned = await db.AgentConversations
            .Where(c => c.UserId == userId)
            .ToListAsync(cancellationToken);
        if (owned.Count == 0) return 0;
        db.AgentConversations.RemoveRange(owned);
        await db.SaveChangesAsync(cancellationToken);
        return owned.Count;
    }

    public async Task<IReadOnlyList<AgentStatusMessageRow>> ListMessagesSinceAsync(
        Instant since, CancellationToken cancellationToken) =>
        await RunAsync(db => db.AgentMessages
            .AsNoTracking()
            .Where(m => m.CreatedAt >= since)
            // arch:db-sort-ok admin status window, identity-ordered chronology
            .OrderByDescending(m => m.CreatedAt)
            .Select(m => new AgentStatusMessageRow(
                m.Conversation.UserId,
                m.CreatedAt,
                m.Role,
                m.PromptTokens,
                m.OutputTokens,
                m.CachedTokens,
                m.Model,
                m.DurationMs,
                m.FetchedDocs,
                m.Outcome))
            .ToListAsync(cancellationToken), cancellationToken);

    public Task<int> CountConversationsInWindowAsync(
        Instant since, Instant until, CancellationToken cancellationToken) =>
        RunAsync(db => db.AgentConversations
            .AsNoTracking()
            .CountAsync(c => c.LastMessageAt >= since && c.LastMessageAt <= until, cancellationToken), cancellationToken);
}
