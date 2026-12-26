using System.Globalization;
using Humans.DemoData.Events;
using Humans.DemoData.People;
using Humans.DemoData.Teams;
using Humans.DemoData.Telling;
using Humans.Shifts.Services;
using Humans.Shifts.Services.Dtos;
using Humans.Teams.Contracts;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Shifts;

/// <summary>
/// Two years of shifts: last year's are done and two people never came; this year's are open since three weeks.
/// </summary>
internal static class ShiftScenes
{
    private static readonly string[] Skills = ["Bartending", "First Aid", "Driving", "Sound", "Electrical", "Construction", "Cooking"];
    private static readonly string[] Quirks = ["Early Bird", "Night Owl", "Sober Shift", "Work In Shade", "Physical Work OK", "No Heights"];
    private static readonly Dictionary<string, string> Languages = new(StringComparer.Ordinal)
    {
        ["es"] = "Spanish",
        ["ca"] = "Catalan",
        ["en"] = "English",
        ["de"] = "German",
        ["it"] = "Italian",
        ["fr"] = "French",
        ["nl"] = "Dutch",
    };

    public static readonly IReadOnlyList<Scene> All =
    [
        .. RotaPlans.All.Select((rota, i) => new Scene(rota.IsLastYear ? -440 + i % 7 : -118 + i, "Coordinators plan their rotas", world => PlanAsync(world, rota))),

        new(SignupPlans.OpenedLastYear, "Last year's shifts open", world => OpenAsync(world)) { Time = new LocalTime(9, 0) },
        new(SignupPlans.Opened, "This year's shifts open", world => OpenAsync(world)) { Time = new LocalTime(9, 0) },

        .. SignupPlans.All.Select((signup, i) => new Scene(signup.On, "Volunteers sign up for shifts", world => SignUpAsync(world, signup))
        {
            Time = new LocalTime(9, 30).PlusMinutes(i * 29 % 780),
        }),
        .. SignupPlans.All.Where(IsForCoordinator).Select(signup => new Scene(signup.On + 1, "Coordinators answer signups", world => AnswerAsync(world, signup))
        {
            Time = new LocalTime(8, 30),
        }),
        .. SignupPlans.All.Where(s => s.Ending is Ending.Bailed).Select(signup => new Scene(Math.Min(signup.On + 4, -71), "Some change their mind", world => BailAsync(world, signup))
        {
            Time = new LocalTime(23, 0),
        }),

        .. PeopleScenes.Everybody.Where(p => p is { Standing: Standing.Active, Number: var n, Joined: < -74 } && n % 5 < 3 && p.Role is not (NamedPeople.Suspended or NamedPeople.Rejected or NamedPeople.SecondAccount or NamedPeople.Gone))
            .Select(person => new Scene(person.Joined + 1, "People say what they are good at", world => IntroduceAsync(world, person)) { Time = new LocalTime(20, 0) }),
        new(-90, "Some can come for the whole build", OfferBuildDaysAsync),
        new(-350, "Two people never came to their shift", ReportNoShowsAsync),
    ];

    private static bool IsForCoordinator(SignupPlan signup) => signup.Ending is Ending.Refused
        || (signup is { Rota.NeedsApproval: true, Ending: Ending.Confirmed } && !TeamPlans.Of(signup.Rota.Team).Leads.Contains(signup.Person.Role, StringComparer.Ordinal));

    /// <summary>Whoever plans the shifts of a team: its first coordinator, or the shifts admin where there is none.</summary>
    private static Person LeadOf(World world, RotaPlan rota) =>
        world.Cast[TeamPlans.Of(rota.Team).Leads.FirstOrDefault() ?? NamedPeople.ShiftsAdmin];

    private static async Task PlanAsync(World world, RotaPlan rota)
    {
        var lead = LeadOf(world, rota);
        var teamId = world.Cast.Id(rota.Team);
        var team = await world.AsAsync(lead, services => services.GetRequiredService<ITeamService>().GetTeamAsync(teamId));
        var url = $"/Teams/{team!.Slug}/Shifts";
        var browser = await world.BrowseAsync(lead);

        var page = await browser.OpenAsync(url);
        var tags = page.QuerySelectorAll("[data-tag-picker=create] label").ToDictionary(
            label => label.TextContent.Trim(), label => label.ParentElement!.QuerySelector("[data-tag-id]")!.GetAttribute("data-tag-id")!, StringComparer.Ordinal);
        await browser.SubmitAsync(url, "form[action$='/Shifts/Rotas']",
            ("Name", rota.Name), ("Priority", rota.Priority.ToString()), ("Policy", rota.NeedsApproval ? "RequireApproval" : "Public"),
            ("Period", rota.Period.ToString()), ("Description", rota.About), ("PracticalInfo", rota.Practical),
            ("TagIds", string.Join(',', rota.Tags.Select(tag => tags[tag]))));

        var eventId = world.Cast.Id(rota.IsLastYear ? EventScenes.LastYear : EventScenes.ThisYear);
        var rows = await world.AsAsync(lead, services => services.GetRequiredService<IShiftRotaRows>().GetRotaRowsAsync());
        var id = rows.Single(r => r.Rota.TeamId == teamId && r.Rota.EventSettingsId == eventId
            && string.Equals(r.Rota.Name, rota.Name, StringComparison.Ordinal)).Rota.Id;
        world.Cast.Add(rota.Key, id);

        if (rota.Slots.Length > 0)
        {
            await browser.SubmitAsync(url, $"form[action$='/{id}/GenerateShifts']",
            [
                ("StartDayOffset", Text(rota.FirstDay)), ("EndDayOffset", Text(rota.LastDay)),
                ("MinVolunteers", Text(rota.Need)), ("MaxVolunteers", Text(rota.Cap)),
                .. rota.Slots.SelectMany((slot, i) => new[] { ($"TimeSlots[{i}].StartTime", slot.Start), ($"TimeSlots[{i}].DurationHours", Text(slot.Hours)) }),
            ]);
        }
        else
        {
            await browser.SubmitAsync(url, $"form[action$='/{id}/ConfigureStaffing']",
                [.. rota.Shifts.SelectMany((shift, i) => new[]
                {
                    ($"Days[{i}].DayOffset", Text(shift.Day)), ($"Days[{i}].MinVolunteers", Text(rota.Need)), ($"Days[{i}].MaxVolunteers", Text(rota.Cap)),
                })]);
        }

        if (rota.IsHidden)
            await browser.SubmitAsync(url, $"form[action$='/{id}/ToggleVisibility']");
    }

    private static async Task OpenAsync(World world)
    {
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
        await browser.SubmitAsync("/Settings", "form[action='/Shifts/Settings']", ("IsShiftBrowsingOpen", "true"));
    }

    private static Task SignUpAsync(World world, SignupPlan signup)
    {
        var person = world.Cast[signup.Person.Role];
        return world.AsAsync(signup.Ending is Ending.Placed ? LeadOf(world, signup.Rota) : person, async services =>
        {
            var signups = services.GetRequiredService<IShiftSignupService>();
            var rota = await FindAsync(world, services, signup.Rota);
            var result = signup switch
            {
                { Ending: Ending.Placed } => await signups.VoluntellAsync(person.Id, ShiftIn(rota, signup).Shift.Id),
                { Shifts.Count: > 1 } => await signups.SignUpRangeAsync(rota.Rota.Id, signup.Shifts[0].Day, signup.Shifts[^1].Day),
                _ => await signups.SignUpAsync(ShiftIn(rota, signup).Shift.Id),
            };
            World.Require(result.Success, $"{person.Name} could not take {signup.Rota.Name} on day {signup.Shifts[0].Day}: {result.Error}");
        });
    }

    private static Task AnswerAsync(World world, SignupPlan signup) => world.AsAsync(LeadOf(world, signup.Rota), async services =>
    {
        var signups = services.GetRequiredService<IShiftSignupService>();
        var id = await FindSignupAsync(world, services, signup);
        var result = signup.Ending is Ending.Refused
            ? await signups.RefuseAsync(id, "Thank you! We need somebody who has done this before.")
            : await signups.ApproveAsync(id);
        World.Require(result.Success, $"{signup.Person.Burner}'s {signup.Rota.Name} could not be answered: {result.Error}");
    });

    private static Task BailAsync(World world, SignupPlan signup) => world.AsAsync(world.Cast[signup.Person.Role], async services =>
    {
        var signups = services.GetRequiredService<IShiftSignupService>();
        const string reason = "My holidays moved, sorry!";
        if (signup.Shifts.Count == 1)
        {
            var bailed = await signups.BailAsync(await FindSignupAsync(world, services, signup), reason);
            World.Require(bailed.Success, $"{signup.Person.Burner} could not bail: {bailed.Error}");
            return;
        }

        var rota = await FindAsync(world, services, signup.Rota);
        var block = ShiftIn(rota, signup).Signups.Single(s => s.UserId == world.Cast[signup.Person.Role].Id).SignupBlockId!.Value;
        var result = await signups.BailRangeAsync(block, reason);
        World.Require(result.ErrorKey is null, $"{signup.Person.Burner} could not bail: {result.ErrorKey}");
    });

    private static Task IntroduceAsync(World world, Character person) => world.AsAsync(world.Cast[person.Role], services =>
    {
        var n = person.Number;
        string[] languages = [.. new[] { person.Language, n % 3 == 0 ? "es" : "en" }.Distinct(StringComparer.Ordinal).Select(l => Languages[l])];
        return services.GetRequiredService<IShiftManagement>().UpdateShiftProfileAsync(new ShiftVolunteerProfileInfo(world.Cast[person.Role].Id,
            [.. Skills.Where((_, i) => (n + i) % 4 == 0)], [.. Quirks.Where((_, i) => (n + i) % 3 == 0)], languages));
    });

    private static async Task OfferBuildDaysAsync(World world)
    {
        foreach (var person in Crowd.All.Where(p => p.Standing is Standing.Active && p.Joined < -200 && p.Number % 5 == 0))
        {
            var set = await world.AsAsync(world.Cast[person.Role], services => services.GetRequiredService<IVolunteerTrackingManagement>()
                .SetAvailabilityAsync(world.Cast[person.Role].Id, world.Cast.Id(EventScenes.ThisYear), [.. Enumerable.Range(-21 + person.Number % 9, 7)]));
            World.Require(set, $"{person.Burner} could not offer build days.");
        }
    }

    private static async Task ReportNoShowsAsync(World world)
    {
        var missed = SignupPlans.All.Where(s => s is { Rota.IsLastYear: true, Rota.Team: TeamPlans.Gate, Ending: Ending.Confirmed }).Skip(3).Take(2);
        foreach (var signup in missed)
        {
            await world.AsAsync(LeadOf(world, signup.Rota), async services =>
            {
                var marked = await services.GetRequiredService<IShiftSignupService>().MarkNoShowAsync(await FindSignupAsync(world, services, signup));
                World.Require(marked.Success, $"{signup.Person.Burner} could not be marked: {marked.Error}");
            });
        }
    }

    private static async Task<ShiftAdminRota> FindAsync(World world, IServiceProvider services, RotaPlan rota) =>
        (await services.GetRequiredService<IShiftRotaRows>().GetRotaRowsAsync([world.Cast.Id(rota.Key)])).Single();

    private static async Task<Guid> FindSignupAsync(World world, IServiceProvider services, SignupPlan signup) =>
        ShiftIn(await FindAsync(world, services, signup.Rota), signup).Signups.Single(s => s.UserId == world.Cast[signup.Person.Role].Id).Id;

    /// <summary>The first shift of the signup.</summary>
    private static ShiftAdminShift ShiftIn(ShiftAdminRota rota, SignupPlan signup) => rota.Shifts.Single(s =>
        s.Shift.DayOffset == signup.Shifts[0].Day && (signup.Shifts[0].Start is not { } start || s.Shift.StartTime == start));

    private static string Text(double number) => number.ToString(CultureInfo.InvariantCulture);
}
