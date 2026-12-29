using Humans.Base.Authorization;
using Humans.Base.Interfaces;
using Humans.Calendar.Data;
using Humans.Gdpr.Contracts;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.Calendar.Services;

/// <summary>The caller's favourite calendar events: a team's event on the calendar of someone who isn't on the team.</summary>
internal sealed class CalendarFavouriteService(
    ICalendarRepository repo,
    ICalendarQueries calendar,
    ICurrentUserContext caller) : IApplicationService, IUserDataContributor, IUserMerge
{
    public async Task<IReadOnlySet<Guid>> GetEventIdsAsync(Guid userId, CancellationToken ct = default) =>
        (await repo.GetFavouriteEventsAsync(userId, ct)).Select(e => e.Id).ToHashSet();

    /// <summary>False when the event is gone. Adding one twice is fine.</summary>
    public async Task<bool> AddAsync(Guid eventId, CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (await calendar.GetEventInfoAsync(eventId, ct) is null) return false;

        await repo.AddFavouriteAsync(userId, eventId, ct);
        return true;
    }

    /// <summary>False when it was not a favourite.</summary>
    public Task<bool> RemoveAsync(Guid eventId, CancellationToken ct = default) =>
        repo.RemoveFavouriteAsync(caller.RequireUserId(), eventId, ct);

    internal const string CalendarFavourites = "CalendarFavourites";

    private static readonly IReadOnlyDictionary<string, string?> Erasure =
        new Dictionary<string, string?>(StringComparer.Ordinal) { [CalendarFavourites] = null };

    public IReadOnlyDictionary<string, string?> ErasureDeclaration => Erasure;

    public async Task<IReadOnlyList<UserDataSlice>> ContributeForUserAsync(Guid userId, CancellationToken ct) =>
        [new UserDataSlice(CalendarFavourites, (await repo.GetFavouriteEventsAsync(userId, ct))
            .OrderBy(e => e.Title, StringComparer.Ordinal)
            .Select(e => new { e.Title })
            .ToList())];

    public Task EraseForUserAsync(Guid userId, CancellationToken ct) => repo.DeleteFavouritesAsync(userId, ct);

    public Task ReassignAsync(
        Guid mergedFromUserId, Guid mergedToUserId, Guid actorUserId, Instant now, CancellationToken ct) =>
        repo.MoveFavouritesAsync(mergedFromUserId, mergedToUserId, ct);
}
