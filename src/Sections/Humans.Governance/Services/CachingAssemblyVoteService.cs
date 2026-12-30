using System.Globalization;
using Humans.Base.Caching;
using Humans.Base.Interfaces.Caching;
using Humans.Email.Contracts;
using Humans.Governance.Domain;
using Humans.Governance.Services.Dtos;
using Microsoft.Extensions.DependencyInjection;

namespace Humans.Governance.Services;

/// <summary>
/// Holds what the home page, the bell and the Governance pages ask on every load: the assembly lists, each agenda,
/// each assembly's results, and each member's vote list and outstanding ballots. An agenda depends on who looks
/// (Board and Admin see an unannounced one) and on their language, so both are in its key.
/// Every write clears all of it, the hourly sweep included, and so does a vote closing, whoever's read closed it.
/// A read from here closes nothing, so a deadline that passes between two sweeps shows up to an hour late on these
/// reads unless something else closes the vote first; a ballot cast after it is refused at once either way.
/// One vote's own page, its results, the live tally and the admin lists are never held; the admin pages' agenda is.
/// </summary>
internal sealed class CachingAssemblyVoteService : IAssemblyVoteService
{
    public const string InnerServiceKey = "assembly-votes-inner";

    /// <summary>Each cache, for the cache statistics page.</summary>
    public static readonly IReadOnlyList<Func<CachingAssemblyVoteService, ICacheStats>> Caches =
    [
        c => c._lists, c => c._agendas, c => c._results, c => c._memberVotes, c => c._outstanding,
    ];

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly Held<Viewer, Lists> _lists;
    private readonly Held<(Guid AssemblyId, Viewer Viewer), GeneralAssemblyAgenda> _agendas;
    private readonly Held<(Guid AssemblyId, Viewer Viewer), AssemblyResults> _results;
    private readonly Held<(Guid UserId, string Culture), IReadOnlyList<AssemblyVoteListItem>> _memberVotes;
    private readonly Held<Guid, IReadOnlyList<Guid>> _outstanding;

    public CachingAssemblyVoteService(IServiceScopeFactory scopeFactory, ILogger<CachingAssemblyVoteService> logger)
    {
        _scopeFactory = scopeFactory;
        _lists = new("Governance.AssemblyLists", logger, (_, ct) => WithInnerAsync(async inner =>
            new Lists(await inner.GetUpcomingAgendasAsync(ct), await inner.GetPastAssembliesAsync(ct)))!);
        _agendas = new("Governance.AssemblyAgendas", logger,
            (key, ct) => WithInnerAsync(inner => inner.GetAgendaAsync(key.AssemblyId, ct)));
        _results = new("Governance.AssemblyResults", logger,
            (key, ct) => WithInnerAsync(inner => inner.GetAssemblyResultsAsync(key.AssemblyId, ct)));
        _memberVotes = new("Governance.MemberVotes", logger,
            (_, ct) => WithInnerAsync(inner => inner.GetVotesForMemberAsync(ct))!);
        _outstanding = new("Governance.OutstandingVotes", logger,
            (userId, ct) => WithInnerAsync(inner => inner.GetOutstandingVotesAsync(userId, ct))!);
    }

    /// <summary>For the writes that do not come through this interface: an erased member and a merged account.</summary>
    public void Clear()
    {
        _lists.Clear();
        _agendas.Clear();
        _results.Clear();
        _memberVotes.Clear();
        _outstanding.Clear();
    }

    public async Task<IReadOnlyList<Guid>> GetOutstandingVotesAsync(Guid userId, CancellationToken ct) =>
        (await _outstanding.GetAsync(userId, ct))!;

    public async Task<IReadOnlyList<AssemblyVoteListItem>> GetVotesForMemberAsync(CancellationToken ct = default)
    {
        var userId = await WithCallerAsync(caller => Task.FromResult(caller.RequireUserId()));
        return (await _memberVotes.GetAsync((userId, CultureInfo.CurrentUICulture.Name), ct))!;
    }

    public async Task<GeneralAssemblyAgenda?> GetAgendaAsync(Guid assemblyId, CancellationToken ct = default) =>
        await _agendas.GetAsync((assemblyId, await ViewerAsync(ct)), ct);

    public async Task<IReadOnlyList<GeneralAssemblyAgenda>> GetUpcomingAgendasAsync(CancellationToken ct = default) =>
        (await _lists.GetAsync(await ViewerAsync(ct), ct))!.Upcoming;

    public async Task<IReadOnlyList<PastAssembly>> GetPastAssembliesAsync(CancellationToken ct = default) =>
        (await _lists.GetAsync(await ViewerAsync(ct), ct))!.Past;

    public async Task<AssemblyResults?> GetAssemblyResultsAsync(Guid assemblyId, CancellationToken ct = default) =>
        await _results.GetAsync((assemblyId, await ViewerAsync(ct)), ct);

    public Task<AssemblyVoteDetail?> GetVoteForMemberAsync(Guid voteId, CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.GetVoteForMemberAsync(voteId, ct));

    public Task<AssemblyVoteResultsView?> GetResultsAsync(Guid voteId, CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.GetResultsAsync(voteId, ct));

    public Task<IReadOnlyList<AssemblyVoteListItem>> GetAllForAdminAsync(CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.GetAllForAdminAsync(ct));

    public Task<AssemblyVoteDraft?> GetDraftAsync(Guid voteId, CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.GetDraftAsync(voteId, ct));

    public Task<string?> FindDraftProblemAsync(AssemblyVoteDraft draft, CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.FindDraftProblemAsync(draft, ct));

    public Task<IReadOnlyList<GeneralAssemblyListItem>> GetAssembliesAsync(CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.GetAssembliesAsync(ct));

    public Task<GeneralAssemblyDraft?> GetAssemblyDraftAsync(Guid assemblyId, CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.GetAssemblyDraftAsync(assemblyId, ct));

    public Task<EmailMessage?> GetAnnouncementAsync(Guid assemblyId, CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.GetAnnouncementAsync(assemblyId, ct));

    public Task<string?> MailAnnouncementToMeAsync(Guid assemblyId, CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.MailAnnouncementToMeAsync(assemblyId, ct));

    public Task<EmailMessage?> GetVotingOpenedAsync(Guid assemblyId, CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.GetVotingOpenedAsync(assemblyId, ct));

    public Task<string?> MailVotingOpenedToMeAsync(Guid assemblyId, CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.MailVotingOpenedToMeAsync(assemblyId, ct));

    public Task<(AssemblyVoteActionResult Result, int Recipients)> MailAgendaOpenedAsync(
        Guid assemblyId, CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.MailAgendaOpenedAsync(assemblyId, ct));

    public Task<BallotShred?> GetBallotShredAsync(Guid assemblyId, CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.GetBallotShredAsync(assemblyId, ct));

    public Task<BallotSubmissionOutcome> CastBallotAsync(
        Guid voteId, AssemblyBallotChoice choice, IReadOnlyList<string>? ranking, CancellationToken ct = default) =>
        WriteAsync(inner => inner.CastBallotAsync(voteId, choice, ranking, ct));

    public Task<(Guid? VoteId, AssemblyVoteActionResult Result)> CreateDraftAsync(
        AssemblyVoteDraft draft, CancellationToken ct = default) =>
        WriteAsync(inner => inner.CreateDraftAsync(draft, ct));

    public Task<AssemblyVoteActionResult> UpdateDraftAsync(
        Guid voteId, AssemblyVoteDraft draft, CancellationToken ct = default) =>
        WriteAsync(inner => inner.UpdateDraftAsync(voteId, draft, ct));

    public Task<int> PreFillTranslationsAsync(
        Guid voteId, IReadOnlyList<string> targetCultures, CancellationToken ct = default) =>
        WriteAsync(inner => inner.PreFillTranslationsAsync(voteId, targetCultures, ct));

    public Task<AssemblyVoteActionResult> DeleteDraftAsync(Guid voteId, CancellationToken ct = default) =>
        WriteAsync(inner => inner.DeleteDraftAsync(voteId, ct));

    public Task<(AssemblyVoteActionResult Result, string? EarlierItem)> OpenAsync(
        Guid voteId, CancellationToken ct = default) =>
        WriteAsync(inner => inner.OpenAsync(voteId, ct));

    public Task<AssemblyVoteActionResult> StopAsync(Guid voteId, CancellationToken ct = default) =>
        WriteAsync(inner => inner.StopAsync(voteId, ct));

    public Task<AssemblyVoteActionResult> CancelAsync(Guid voteId, string reason, CancellationToken ct = default) =>
        WriteAsync(inner => inner.CancelAsync(voteId, reason, ct));

    // A peek is listed on the results page, so it is a write here.
    public Task<(AssemblyVoteResult? Result, AssemblyElections? Elections, bool Recorded)> PeekAsync(
        Guid voteId, CancellationToken ct = default) =>
        WriteAsync(inner => inner.PeekAsync(voteId, ct));

    public Task<int> RunSweepAsync(CancellationToken ct = default) =>
        WriteAsync(inner => inner.RunSweepAsync(ct));

    public Task<Guid?> CreateAssemblyAsync(GeneralAssemblyDraft draft, CancellationToken ct = default) =>
        WriteAsync(inner => inner.CreateAssemblyAsync(draft, ct));

    public Task<AssemblyVoteActionResult> UpdateAssemblyAsync(
        Guid assemblyId, GeneralAssemblyDraft draft, CancellationToken ct = default) =>
        WriteAsync(inner => inner.UpdateAssemblyAsync(assemblyId, draft, ct));

    public Task<AssemblyVoteActionResult> DeleteAssemblyAsync(Guid assemblyId, CancellationToken ct = default) =>
        WriteAsync(inner => inner.DeleteAssemblyAsync(assemblyId, ct));

    public Task<int> PreFillAssemblyTranslationsAsync(
        Guid assemblyId, IReadOnlyList<string> targetCultures, CancellationToken ct = default) =>
        WriteAsync(inner => inner.PreFillAssemblyTranslationsAsync(assemblyId, targetCultures, ct));

    public Task<(AssemblyVoteActionResult Result, int Recipients)> AnnounceAsync(
        Guid assemblyId, IndicativeAudience audience, CancellationToken ct = default) =>
        WriteAsync(inner => inner.AnnounceAsync(assemblyId, audience, ct));

    public Task<(AssemblyVoteActionResult Result, string? RefusedItem, string? EarlierItem, int Opened)> OpenAgendaAsync(
        Guid assemblyId, bool mailBoardOnly, CancellationToken ct = default) =>
        WriteAsync(inner => inner.OpenAgendaAsync(assemblyId, mailBoardOnly, ct));

    public Task<(AssemblyVoteActionResult Result, int Stopped)> StopAgendaAsync(
        Guid assemblyId, CancellationToken ct = default) =>
        WriteAsync(inner => inner.StopAgendaAsync(assemblyId, ct));

    public Task<(AssemblyVoteActionResult Result, int Shredded)> ShredBallotsAsync(
        Guid assemblyId, CancellationToken ct = default) =>
        WriteAsync(inner => inner.ShredBallotsAsync(assemblyId, ct));

    /// <summary>Clears even when the write throws or is refused: it may have closed a lapsed vote on its way.</summary>
    private async Task<T> WriteAsync<T>(Func<IAssemblyVoteService, Task<T>> write)
    {
        try
        {
            return await WithInnerAsync(write);
        }
        finally
        {
            Clear();
        }
    }

    private async Task<T> WithInnerAsync<T>(Func<IAssemblyVoteService, Task<T>> work)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredKeyedService<IAssemblyVoteService>(InnerServiceKey));
    }

    private async Task<Viewer> ViewerAsync(CancellationToken ct) =>
        new(await WithCallerAsync(caller => caller.IsBoardOrAdminAsync(ct)), CultureInfo.CurrentUICulture.Name);

    private async Task<T> WithCallerAsync<T>(Func<GovernanceCaller, Task<T>> ask)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        return await ask(scope.ServiceProvider.GetRequiredService<GovernanceCaller>());
    }

    private readonly record struct Viewer(bool IsBoardOrAdmin, string Culture);

    private sealed record Lists(IReadOnlyList<GeneralAssemblyAgenda> Upcoming, IReadOnlyList<PastAssembly> Past);

    private sealed class Held<TKey, TValue>(
        string name, ILogger logger, Func<TKey, CancellationToken, Task<TValue?>> load)
        : TrackedCache<TKey, TValue>(name, warmOnStartup: false, logger)
        where TKey : notnull
    {
        protected override async ValueTask<TValue?> LoadRowAsync(TKey key, CancellationToken ct) => await load(key, ct);
    }
}
