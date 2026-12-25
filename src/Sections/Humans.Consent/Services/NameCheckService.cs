using System.Text;
using Humans.Audit.Contracts;
using Humans.Base.Extensions;
using Humans.Base.Interfaces;
using Humans.Consent.Data;
using Humans.Consent.Domain;
using Humans.Gdpr.Contracts;
using Humans.LLMs.Contracts;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.Consent.Services;

/// <summary>
/// Asks a small model which legal names look made up, in batches, and keeps the answers. An answer is a hint for a
/// reviewer: it contacts nobody and changes nothing about the person.
/// </summary>
internal sealed class NameCheckService(
    INameCheckRepository repo,
    IUserService users,
    HoldListService holdList,
    ILLMsService llms,
    IAuditLogService auditLog,
    ConsentCaller caller,
    ICronRunNow cron,
    IClock clock,
    ILogger<NameCheckService> logger) : IApplicationService, IUserDataContributor
{
    internal const string NameCheckSlice = "NameCheck";
    internal const string JobId = "consent-name-check";
    internal const string Caller = "Consent";
    internal const string Model = "claude-haiku-5-5";

    /// <summary>Large enough to spread the instructions' cost over many names, small enough to read each one.</summary>
    internal const int BatchSize = 100;

    private const int MaxOutputTokens = 16000;

    /// <summary>
    /// False until an Admin's first run has saved an answer. Only a real run saves a name without a mark; the demo
    /// story saves marks alone.
    /// </summary>
    public async Task<bool> HasStartedAsync(CancellationToken ct = default) =>
        (await repo.GetAllAsync(ct)).Any(c => c.Reason is null);

    /// <summary>Starts the first run, over every active member. False when it has already run.</summary>
    public async Task<bool> StartFirstRunAsync(CancellationToken ct = default)
    {
        var actorUserId = await caller.RequireAdminAsync(ct);
        if (await HasStartedAsync(ct))
            return false;
        cron.Run<NameCheckService>(JobId, (names, token) => names.RunAsync(token));
        await auditLog.LogAsync(ConsentAuditActions.NameCheckStarted, NameCheckSlice, Guid.Empty,
            "Started the first name check by Claude Haiku", actorUserId);
        return true;
    }

    /// <summary>The scheduled run. It sends nothing until an Admin has done the first run.</summary>
    public async Task RunWeeklyAsync(CancellationToken ct = default)
    {
        if (await HasStartedAsync(ct))
            await RunAsync(ct);
        else
            logger.LogInformation("Name check skipped: an Admin has not started the first run");
    }

    /// <summary>
    /// Checks every new or changed name. A batch that gets no usable answer is asked again next time; the run then
    /// throws, so the job shows as failed.
    /// </summary>
    public async Task RunAsync(CancellationToken ct = default)
    {
        int asked = 0, marked = 0, failed = 0;
        foreach (var batch in (await GetUncheckedAsync(ct)).Chunk(BatchSize))
        {
            ct.ThrowIfCancellationRequested();
            var (reasons, outOfCredit) = await AskAsync(batch, ct);
            if (reasons is null)
            {
                failed += batch.Length;
                if (outOfCredit)
                    break;
                continue;
            }

            asked += batch.Length;
            marked += reasons.Count;
            await SaveAsync(batch, reasons, ct);
        }

        if (asked > 0)
            await auditLog.LogAsync(ConsentAuditActions.NamesChecked, NameCheckSlice, Guid.Empty,
                $"Asked Claude Haiku about {asked} legal names; {marked} marked for a reviewer", jobName: nameof(NameCheckService));
        if (failed > 0)
            throw new InvalidOperationException($"The name check got no usable answer for {failed} names. They are asked again next time.");
    }

    /// <summary>Why the model marked each person, only where the name is still the one it saw.</summary>
    public async Task<IReadOnlyDictionary<Guid, string>> GetReasonsAsync(
        IEnumerable<UserInfo> people, CancellationToken ct = default)
    {
        var checks = (await repo.GetAllAsync(ct)).Where(c => c.Reason is not null).ToDictionary(c => c.UserId);
        return people
            .Where(p => checks.TryGetValue(p.Id, out var check) && IsAbout(check, p))
            .ToDictionary(p => p.Id, p => checks[p.Id].Reason!);
    }

    private async Task<IReadOnlyList<UserInfo>> GetUncheckedAsync(CancellationToken ct)
    {
        var screen = await holdList.GetScreenAsync(ct);
        var checks = (await repo.GetAllAsync(ct)).ToDictionary(c => c.UserId);
        return
        [
            .. (await users.GetAllUserInfosAsync(ct)).Where(u =>
                u.IsActive && !u.IsFake && u.FullName.Length > 0
                && screen.Check(u.FirstName, u.LastName) is null
                && !(checks.TryGetValue(u.Id, out var check) && IsAbout(check, u))),
        ];
    }

    private async Task<(IReadOnlyDictionary<int, string>? Reasons, bool OutOfCredit)> AskAsync(
        IReadOnlyList<UserInfo> batch, CancellationToken ct)
    {
        var request = new LLMRequest(
            Caller,
            Model,
            NameCheckPrompt.Instructions,
            [new LLMMessage("user", NameCheckPrompt.Request([.. batch.Select(u => (u.FirstName, u.LastName))]), null, null)],
            Tools: [],
            MaxOutputTokens,
            JsonOutputSchema: NameCheckPrompt.Schema,
            Effort: "low");

        var text = new StringBuilder();
        LLMStreamEvent? final = null;
        await foreach (var evt in llms.StreamAsync(request, ct))
        {
            text.Append(evt.TextDelta);
            if (evt.Final is not null)
                final = evt;
        }

        var stopReason = final?.Final?.StopReason;
        var reasons = final?.Failure is null && stopReason is "end_turn"
            ? NameCheckPrompt.Parse(text.ToString(), batch.Count)
            : null;
        if (reasons is null)
            logger.LogWarning("Name check batch of {Count} got no usable answer: {Reason}",
                batch.Count, final?.Failure?.Reason ?? stopReason ?? "stream_incomplete");
        return (reasons, final?.Failure?.OutOfCredit is true);
    }

    private async Task SaveAsync(
        IReadOnlyList<UserInfo> batch, IReadOnlyDictionary<int, string> reasons, CancellationToken ct)
    {
        // Someone may have deleted their account or changed their name while the model was reading.
        var current = (await users.GetAllUserInfosAsync(ct)).Where(u => u.IsActive).ToDictionary(u => u.Id);
        var now = clock.GetCurrentInstant();
        await repo.SaveAsync(
        [
            .. batch
                .Select((sent, i) => new NameCheck
                {
                    UserId = sent.Id,
                    Name = sent.FullName,
                    Reason = reasons.GetValueOrDefault(i),
                    CheckedAt = now,
                })
                .Where(c => current.TryGetValue(c.UserId, out var person) && IsAbout(c, person)),
        ], ct);
    }

    /// <summary>For the demo story, whose people are never sent to the model.</summary>
    internal Task SaveMarkAsync(UserInfo person, string reason, CancellationToken ct) =>
        repo.SaveAsync(
            [new NameCheck { UserId = person.Id, Name = person.FullName, Reason = reason, CheckedAt = clock.GetCurrentInstant() }], ct);

    private static bool IsAbout(NameCheck check, UserInfo person) =>
        string.Equals(check.Name, person.FullName, StringComparison.Ordinal);

    /// <summary>Survivor first, then merged-away ids.</summary>
    public async Task<IReadOnlyList<UserDataSlice>> ContributeForUserAsync(Guid userId, CancellationToken ct)
    {
        var info = await users.GetUserInfoAsync(userId, ct);
        var checks = await repo.GetByUserIdsAsync(info?.AllUserIds ?? [userId], ct);
        object? data = checks.Count == 0
            ? null
            : checks.OrderBy(c => c.UserId == (info?.Id ?? userId) ? 0 : 1)
                .Select(c => new { c.UserId, c.Name, c.Reason, CheckedAt = c.CheckedAt.ToIso8601() })
                .ToList();
        return [new UserDataSlice(NameCheckSlice, data)];
    }

    private static readonly IReadOnlyDictionary<string, string?> Erasure =
        new Dictionary<string, string?>(StringComparer.Ordinal) { [NameCheckSlice] = null };

    public IReadOnlyDictionary<string, string?> ErasureDeclaration => Erasure;

    public Task EraseForUserAsync(Guid userId, CancellationToken ct) => repo.DeleteAsync(userId, ct);
}
