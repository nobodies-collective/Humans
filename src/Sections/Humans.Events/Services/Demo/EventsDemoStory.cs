using Humans.Base.Authorization;
using Humans.Base.Demo;
using Humans.Camps.Contracts;
using Humans.Events.Services.Dtos;
using Humans.Events.Domain;
using Humans.Settings.Contracts;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.Events.Services.Demo;

internal sealed class EventsDemoStory(
    CachingEventService events, EventsCaller caller, ISettingsService settings, ICampService camps,
    IUserService users, IClock clock) : IDemoStory
{
    private const string EventPrefix = "events:submission:";
    private const string FavouritePrefix = "events:favourite:";

    public DemoStoryKey Key => new("events");
    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey, new("camps")];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        var guide = await events.GetGuideSettingsAsync(ct);
        var context = guide is null ? null : await settings.GetEventSettingsByIdAsync(guide.EventSettingsId, ct);
        var category = (await events.GetActiveCategoriesAsync(ct)).FirstOrDefault();
        var venue = (await events.GetActiveVenuesAsync(ct)).FirstOrDefault();
        if (guide is null || !guide.SubmissionWindow.IsOpenAt(clock.GetCurrentInstant()) || context is null
            || category is null || venue is null)
        {
            world.Report("events: an open guide window, event, category and venue are required; configuration was left unchanged.");
            return;
        }
        var crowd = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        var madeCamps = await world.MadeAsync("camps:camp:", ct);
        if (!crowd.TryGetValue(DemoCast.HumanKey(11), out var person)
            || !crowd.TryGetValue(DemoCast.HumanKey(12), out var lead)
            || !await IsFakeAsync(person, ct) || !await IsFakeAsync(lead, ct)
            || !madeCamps.TryGetValue($"camps:camp:{context.Id:N}:moon", out var campId)
            || await camps.GetCampByIdAsync(campId, ct) is not { } camp || !camp.IsEventManager(lead)
            || camp.GetSeasonForEvent(context.Id) is null)
        {
            world.Report("events: unchanged fake cast actors and their recorded demo barrio are required.");
            return;
        }
        await caller.RequireManagerAsync(world.ActorUserId, ct);
        var start = context.GateOpeningDate.At(new LocalTime(11, 0)).InZoneLeniently(context.TimeZone).ToInstant();
        foreach (var (key, author, barrio, approved) in new (string, Guid, Guid?, bool)[]
                 {
                     ("personal-pending", person, null, false),
                     ("personal-approved", person, null, true),
                     ("barrio-approved", lead, campId, true),
                     ("barrio-pending", lead, campId, false),
                 })
        {
            var eventId = await world.EnsureAsync($"{EventPrefix}{context.Id:N}:{key}",
                async (id, token) => await events.GetEventForModerationAsync(id, token) is not null,
                async (id, token) =>
                {
                    var existing = await events.GetEventForModerationAsync(id, token);
                    if (existing is null)
                    {
                        var result = await events.SubmitEventAsync(new Event
                        {
                            Id = id,
                            SubmitterUserId = author,
                            CampId = barrio,
                            GuideSharedVenueId = barrio is null ? venue.Id : null,
                            CategoryId = category.Id,
                            Title = barrio is null ? "Demo welcome workshop" : "Demo barrio tea gathering",
                            Description = "An invented gathering for local screen reviews.",
                            StartAt = start,
                            DurationMinutes = 60,
                            Status = EventStatus.Draft,
                        }, ct: token);
                        if (result.ErrorKey is not null)
                            throw new InvalidOperationException($"Could not submit demo event: {result.ErrorKey}");
                        existing = await events.GetEventForModerationAsync(id, token);
                    }
                    if (approved && existing?.Status == EventStatus.Pending)
                    {
                        var outcome = await events.ApplyModerationAsync(id, EventModerationActionType.Approved,
                            "Demo guide entry.", null, world.ActorUserId, token);
                        if (outcome != ModerationOutcome.Applied)
                            throw new InvalidOperationException($"Could not approve demo event: {outcome}");
                    }
                    return id;
                }, ct);
            if (!approved || await events.GetApprovedEventByIdAsync(eventId, ct) is null) continue;
            await world.EnsureAsync($"{FavouritePrefix}{person:N}:{eventId:N}",
                async (id, token) => (await events.GetFavouriteEventIdsAsync(person, token)).Contains(id),
                async (_, token) =>
                {
                    var outcome = await events.AddFavouriteAsync(person, eventId, null, token);
                    if (outcome is not (AddFavouriteOutcome.Added or AddFavouriteOutcome.AlreadyExists))
                        throw new InvalidOperationException($"Could not favourite demo event: {outcome}");
                    return eventId;
                }, ct);
        }
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var (key, id) in await world.MadeAsync("events:", ct))
        {
            try
            {
                if (key.StartsWith(FavouritePrefix, StringComparison.Ordinal))
                {
                    await world.MarkLeftBehindAsync(key,
                        "Bookmark retained: normal unfavourite can remove tester bookmarks too; cast erasure owns cleanup.", ct);
                    continue;
                }
                else if (await events.GetEventForModerationAsync(id, ct) is { Status: not EventStatus.Withdrawn } entry
                         && (!entry.CanWithdraw || !await events.ModeratorWithdrawAsync(id, world.ActorUserId, ct)))
                {
                    await world.MarkLeftBehindAsync(key, $"A {entry.Status} event cannot be withdrawn.", ct);
                    continue;
                }
                await world.MarkRetiredAsync(key, ct);
            }
            catch (AccessDeniedException)
            {
                await world.MarkLeftBehindAsync(key, "The initiating actor can no longer moderate this entry.", ct);
            }
        }
    }

    private async Task<bool> IsFakeAsync(Guid id, CancellationToken ct) =>
        await users.GetUserInfoAsync(id, ct) is { IsFake: true } person && person.Id == id;
}
