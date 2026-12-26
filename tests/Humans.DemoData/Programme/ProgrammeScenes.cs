using System.Globalization;
using Humans.DemoData.Barrios;
using Humans.DemoData.Events;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Humans.Events.Domain;
using Humans.Events.Services;
using Humans.Events.Services.Dtos;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using NodaTime.Text;

namespace Humans.DemoData.Programme;

/// <summary>
/// The programme of the event: barrios and people send in what they want to do, a moderator reads it, and everybody
/// saves what they don't want to miss.
/// </summary>
internal static class ProgrammeScenes
{
    private const int Opens = -95;
    private const int LastAnswer = -72;

    public static readonly IReadOnlyList<Scene> All =
    [
        new(Opens, "The programme opens", OpenAsync),
        .. ProgrammePlans.All.Select((act, i) => new Scene(SentOn(act, i), "Ideas for the programme come in", world => SendAsync(world, act))
        {
            Time = new LocalTime(11, 0).PlusMinutes(i * 7),
        }),
        .. ProgrammePlans.All.Select((act, i) => (Act: act, Day: Math.Min(SentOn(act, i) + 3, LastAnswer))).Where(x => x.Act.Verdict is not Verdict.Waiting)
            .Select(x => new Scene(x.Day, "The programme is read", world => JudgeAsync(world, x.Act)) { Time = new LocalTime(21, 0) }),
        .. ProgrammePlans.All.Where(act => act.Verdict is Verdict.Withdrawn or Verdict.Corrected or Verdict.Improved)
            .Select(act => new Scene(LastAnswer, "Hosts change their mind", world => ChangeAsync(world, act)) { Time = new LocalTime(22, 0) }),
        new(-77, "A barrio uploads its spreadsheet", UploadAsync),
        new(-75, "The spreadsheet is read", async world =>
        {
            foreach (var entry in (await WaitingAsync(world)).Where(e => e.CampId == world.Cast.Id(ProgrammePlans.Uploader) && e.PriorityRank < 3))
                await ModerateAsync(world, entry.Id, "Approve");
        }),
        new(-71, "People save what they don't want to miss", SaveFavouritesAsync),
        new(-71, "Somebody hides what isn't for them", world => world.AsAsync(BarrioScenes.LeadOf(world, BarrioPlans.Of(BarrioPlans.Family)), services =>
            services.GetRequiredService<IEventManagement>().SavePreferenceAsync(BarrioScenes.LeadOf(world, BarrioPlans.Of(BarrioPlans.Family)).Id, ["adults", "party"]))),
    ];

    private static async Task OpenAsync(World world)
    {
        var founder = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
        await founder.SubmitAsync("/Settings", "form[action='/Events/Admin/Settings']",
            ("EventSettingsId", $"{world.Cast.Id(EventScenes.ThisYear)}"), ("SubmissionOpenAt", Moment(world, Opens, 9)),
            ("SubmissionCloseAt", Moment(world, -21, 23)), ("GuidePublishAt", Moment(world, -14, 12)), ("MaxPrintSlots", "60"));

        var admin = await world.BrowseAsync(world.Cast[NamedPeople.EventsAdmin]);
        foreach (var (venue, i) in ProgrammePlans.Venues.Select((venue, i) => (venue, i)))
        {
            await admin.SubmitAsync("/Events/Admin/Venues/Create", "form[action='/Events/Admin/Venues/Create']",
                ("Name", venue.Name), ("Description", venue.About), ("LocationDescription", venue.Where),
                ("DisplayOrder", Number(i + 1)), ("IsActive", venue.IsUsed ? "true" : "false"));
        }

        await AsReaderAsync(world, async programme =>
        {
            foreach (var venue in await programme.GetAllVenuesAsync())
                world.Cast.Add(VenueKey(venue.Name), venue.Id);
            foreach (var kind in await programme.GetAllCategoriesAsync())
                world.Cast.Add(KindKey(kind.Name), kind.Id);
        });
    }

    private static async Task SendAsync(World world, Act act)
    {
        var browser = await world.BrowseAsync(act.IsBarrio ? BarrioScenes.LeadOf(world, BarrioPlans.Of(act.By)) : world.Cast[act.By]);
        List<(string, string)> fields =
        [
            ("Title", act.Title), ("Description", act.About), ("CategoryId", $"{world.Cast.Id(KindKey(act.Kind))}"),
            ("StartDate", DateOf(world, act.Day)), ("StartTime", (act.Starts ?? LocalTime.Midnight).ToString("HH:mm", CultureInfo.InvariantCulture)),
            ("LocationNote", act.Where ?? ""), ("Host", act.Host ?? ""),
            ("IsRecurring", act.Repeats.Length > 0 ? "true" : "false"), ("RecurrenceDays", string.Join(',', act.Repeats.Select(Number))),
        ];
        // The page's own script takes the length away when something lasts all day.
        if (act.Starts is not null)
            fields.Add(("DurationMinutes", Number(act.Minutes)));
        if (act.IsBarrio)
        {
            var url = $"/Events/Barrio/{await SlugAsync(world, act)}/Submit";
            await browser.SubmitAsync(url, $"form[action='{url}']", [.. fields, ("PriorityRank", Number(act.Priority))]);
        }
        else
        {
            await browser.SubmitAsync("/Events/Submit", "form[action='/Events/Submit']",
                [.. fields, ("VenueId", $"{world.Cast.Id(VenueKey(act.Venue))}"), ("IsAllDay", act.Starts is null ? "true" : "false")]);
        }

        world.Cast.Add(KeyOf(act), (await WaitingAsync(world)).Single(e => string.Equals(e.Title, act.Title, StringComparison.Ordinal)).Id);
    }

    private static Task JudgeAsync(World world, Act act) => ModerateAsync(world, world.Cast.Id(KeyOf(act)), act.Verdict switch
    {
        Verdict.Rejected => "Reject",
        Verdict.SentBack or Verdict.Improved => "RequestEdit",
        _ => "Approve",
    }, act.Verdict is Verdict.Corrected ? null : act.Reason);

    private static async Task ModerateAsync(World world, Guid entry, string answer, string? reason = null)
    {
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.EventsAdmin]);
        var form = $"form[action='/Events/Moderate/{answer}']:has(input[value='{entry}'])";
        await (reason is null ? browser.SubmitAsync("/Events/Moderate", form) : browser.SubmitAsync("/Events/Moderate", form, ("Reason", reason)));
    }

    private static async Task ChangeAsync(World world, Act act)
    {
        var id = world.Cast.Id(KeyOf(act));
        if (act.Verdict is Verdict.Corrected)
        {
            var admin = await world.BrowseAsync(world.Cast[NamedPeople.EventsAdmin]);
            await admin.SubmitAsync($"/Events/Moderate/{id}/Edit", $"form[action='/Events/Moderate/{id}/Edit']",
                ("DurationMinutes", Number(act.Minutes - 30)), ("StartTime", "22:30"), ("Note", act.Reason!));
        }
        else if (act.Verdict is Verdict.Withdrawn)
        {
            var host = await world.BrowseAsync(world.Cast[act.By]);
            await host.SubmitAsync("/Events/MySubmissions", $"form[action='/Events/Submit/{id}/Withdraw']");
        }
        else
        {
            var host = await world.BrowseAsync(BarrioScenes.LeadOf(world, BarrioPlans.Of(act.By)));
            var url = $"/Events/Barrio/{await SlugAsync(world, act)}/{id}/Edit";
            await host.SubmitAsync(url, $"form[action='{url}']",
                ("Description", $"{act.About} Hay cubo, manta y una persona que solo mira el fuego."), ("LocationNote", "Junto al fuego grande, no en el taller"));
        }
    }

    private static async Task UploadAsync(World world)
    {
        var barrio = BarrioPlans.Of(ProgrammePlans.Uploader);
        var lead = BarrioScenes.LeadOf(world, barrio);
        await world.AsAsync(lead, async services =>
        {
            var rows = ProgrammePlans.Uploaded(day => DateOf(world, day))
                .Select(row => row.RecurrenceDays is null ? row : row with { RecurrenceDays = EventRecurrenceDays.OffsetsToDisplayDays(row.RecurrenceDays, world.Gate) });
            var made = await services.GetRequiredService<IEventManagement>().BulkImportAsync(
                world.Cast.Id(barrio.Key), lead.Id, [.. rows], world.Gate, eventEndOffset: 6, World.Zone);
            World.Require(!made.HasErrors, $"The spreadsheet was refused: {made.RefusalKey} {string.Join("; ", made.Errors.SelectMany(e => e.Errors))}");
        });
    }

    /// <summary>The volunteer saves too much for one evening, on purpose. Others save a few.</summary>
    private static async Task SaveFavouritesAsync(World world)
    {
        Act[] open = [.. ProgrammePlans.All.Where(act => act.Verdict is Verdict.Approved)];
        await SaveAsync(world, NamedPeople.Volunteer, open.Where((act, i) => i % 4 == 0 || act.By is NamedPeople.Volunteer));
        await SaveAsync(world, NamedPeople.Keen, open.Where((_, i) => i % 3 == 1));
        foreach (var person in Crowd.All.Where(p => p.Standing is Standing.Active && p.Joined < -80 && p.Number % 3 == 0))
            await SaveAsync(world, person.Role, open.Where((_, i) => (i * 7 + person.Number) % 13 == 0));
    }

    private static Task SaveAsync(World world, string who, IEnumerable<Act> acts) => world.AsAsync(world.Cast[who], async services =>
    {
        var programme = services.GetRequiredService<IEventManagement>();
        foreach (var (act, i) in acts.Select((act, i) => (act, i)))
        {
            // Something that happens every day is saved for one of them, or for all.
            int? day = act.Repeats.Length > 0 && i % 3 > 0 ? act.Repeats[i % act.Repeats.Length] : null;
            var saved = await programme.AddFavouriteAsync(world.Cast[who].Id, world.Cast.Id(KeyOf(act)), day);
            World.Require(saved is AddFavouriteOutcome.Added, $"{act.Title} could not be saved: {saved}");
        }
    });

    private static Task<IReadOnlyList<EventInfo>> WaitingAsync(World world) => world.AsAsync(world.Cast[NamedPeople.EventsAdmin], services =>
        services.GetRequiredService<IEventManagement>().GetEventsByStatusAsync(EventStatus.Pending));

    private static Task AsReaderAsync(World world, Func<IEventManagement, Task> act) =>
        world.AsAsync(world.Cast[NamedPeople.EventsAdmin], services => act(services.GetRequiredService<IEventManagement>()));

    private static async Task<string> SlugAsync(World world, Act act) => (await BarrioScenes.BarrioAsync(world, BarrioPlans.Of(act.By))).Slug;

    private static int SentOn(Act act, int number) => act.Verdict is Verdict.Waiting ? -73 + number % 3 : Opens + 2 + number * 5 % 18;

    private static string KeyOf(Act act) => $"act:{act.Title}";

    private static string VenueKey(string name) => $"venue:{name}";

    private static string KindKey(string name) => $"act-kind:{name}";

    private static string DateOf(World world, int day) => LocalDatePattern.Iso.Format(world.Gate.PlusDays(day));

    private static string Moment(World world, int day, int hour) => string.Create(CultureInfo.InvariantCulture, $"{DateOf(world, day)}T{hour:D2}:00");

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
