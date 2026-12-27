using Humans.Base.Constants;
using Humans.Base.Enums;
using Humans.Consent.Contracts;
using Humans.Consent.Services;
using Humans.DemoData.Telling;
using Humans.Onboarding.Contracts;
using Humans.Teams.Contracts;
using Humans.Users.Contracts;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.People;

/// <summary>
/// Two years of people joining: most finish, some stop halfway, a few leave or are sent away. Whoever has a job in
/// the association gets the role that goes with it.
/// </summary>
internal static class PeopleScenes
{
    private const string Phone = "Mozilla/5.0 (Linux; Android 15) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Mobile Safari/537.36";

    public static readonly IReadOnlyList<Character> Everybody =
        [.. NamedPeople.All.Select((person, i) => person with { Number = i }), .. Crowd.All];

    private static readonly Dictionary<string, Character> ByRole = Everybody.ToDictionary(p => p.Role, StringComparer.Ordinal);

    public static readonly IReadOnlyList<Scene> All =
    [
        .. Everybody.Select((person, i) => new Scene(person.Joined, "People join", world => JoinAsync(world, person))
        {
            // Not all on the hour: signups come at every time of the day.
            Time = new LocalTime(8, 0).PlusMinutes(i * 37 % 840),
        }),

        new(-799, "The founder becomes an admin", world => GiveRoleAsync(world, NamedPeople.Founder, RoleNames.Admin, by: NamedPeople.Installer))
        {
            Time = new LocalTime(22, 0),
        },
        new(-793, "The board and the admins get their roles", async world =>
        {
            await SeatAsync(world, NamedPeople.Founder, null);
            await SeatAsync(world, NamedPeople.Chair, "President");
            await SeatAsync(world, NamedPeople.Secretary, "Secretary");
            await SeatAsync(world, NamedPeople.Treasurer, "Treasurer");
            await GiveRoleAsync(world, NamedPeople.Treasurer, "FinanceAdmin");
            await GiveRoleAsync(world, NamedPeople.TeamsAdmin, "TeamsAdmin");
            await GiveRoleAsync(world, NamedPeople.TeamsAdmin, "RolesAdmin");
            await GiveRoleAsync(world, NamedPeople.ConsentAdmin, "ConsentAdmin");
            await GiveRoleAsync(world, NamedPeople.ConsentAdmin, "UsersAdmin");
            await GiveRoleAsync(world, NamedPeople.FormerOrganiser, "TicketsAdmin", "Until we find somebody else");
        }),
        new(-755, "Somebody takes over shifts", world => GiveRoleAsync(world, NamedPeople.ShiftsAdmin, "ShiftsAdmin")),
        new(-605, "Somebody looks after the barrios", world => GiveRoleAsync(world, NamedPeople.CampsAdmin, "CampsAdmin")),
        new(-600, "Somebody looks after the kitchen", async world =>
        {
            await GiveRoleAsync(world, NamedPeople.CantinaAdmin, "CantinaAdmin");
            await GiveRoleAsync(world, NamedPeople.CantinaAdmin, "RideshareAdmin");
        }),
        new(-600, "Somebody looks after the store", world => GiveRoleAsync(world, NamedPeople.StoreAdmin, "StoreAdmin")),
        new(-460, "Somebody looks after the programme", world => GiveRoleAsync(world, NamedPeople.EventsAdmin, "EventsAdmin")),
        new(-415, "Somebody takes over tickets", world => GiveRoleAsync(world, NamedPeople.TicketsAdmin, "TicketsAdmin")),

        .. Enumerable.Range(0, 12).Select(i => new Scene(-740 + i * 60, "New people are looked at", ReviewAsync)),
        new(-76, "New people are looked at", ReviewAsync),

        new(-160, "Somebody signs up with an invented name", async world =>
        {
            var browser = await world.BrowseAsync(world.Cast[NamedPeople.ConsentAdmin]);
            await browser.SubmitAsync($"/Users/Admin/{world.Cast[NamedPeople.Rejected].Id}", "form[action$='/Reject']",
                ("reason", "This is not a real name, and three messages went unanswered."));
        }),
        new(-139, "Two accounts turn out to be one person", async world =>
        {
            var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
            var (kept, second) = (world.Cast[NamedPeople.Twice].Id, world.Cast[NamedPeople.SecondAccount].Id);
            await browser.SubmitAsync($"/Users/Admin/AccountMerges?a={kept}&b={second}", "form[action$='/Merge']",
                ("survivorUserId", $"{kept}"), ("archivedUserId", $"{second}"), ("notes", "Same person, lost access to the old address."));
        }),
        new(-112, "Somebody's name needs a second look", async world =>
        {
            var browser = await world.BrowseAsync(world.Cast[NamedPeople.ConsentAdmin]);
            await browser.SubmitAsync($"/Consent/ReviewQueue/{world.Cast[NamedPeople.Flagged].Id}", "form[action$='/Flag']",
                ("notes", "Asked for the name on their ID. Waiting for an answer."));
            await browser.SubmitAsync($"/Consent/ReviewQueue/{world.Cast[NamedPeople.Flagged].Id}", "form[action*='/LegalNames/AskForFix/']");
        }),
        new(-91, "Somebody got married and has a new name", world => AskForNameAsync(world, "person-133", Of("person-133").First, $"{Of("person-133").Last}-Okafor")),
        new(-90, "The new name is approved", world => AnswerNameAsync(world, "Approve")),
        new(-88, "Somebody wants their burner name on paper", world => AskForNameAsync(world, "power-lead", "Amp", "De Santis")),
        new(-87, "A burner name is not a legal name", world => AnswerNameAsync(world, "Decline")),
        new(-71, "Somebody asks for their full family name", world => AskForNameAsync(world, "ohana-lead", "Beatriz", "Lobo Antunes Pires")),
        new(-105, "Somebody is suspended", async world =>
        {
            var browser = await world.BrowseAsync(world.Cast[NamedPeople.ConsentAdmin]);
            await browser.SubmitAsync($"/Users/Admin/{world.Cast[NamedPeople.Suspended].Id}", "form[action$='/Suspend']",
                ("notes", "Repeated complaints after the summer meet-up. The board talks to them first."));
        }),
        new(-95, "People who didn't sign in time are suspended", world => world.RunJobAsync("users-suspend-non-compliant")),

        new(-188, "Somebody asks to be forgotten", world => LeaveAsync(world, NamedPeople.Gone)),
        new(-157, "The app forgets whoever asked for it a month ago", world => world.RunJobAsync("users-account-deletions")),
        new(-84, "Somebody asks to be forgotten", world => LeaveAsync(world, NamedPeople.Leaving)),
        new(-72, "Somebody else asks to be forgotten", world => LeaveAsync(world, NamedPeople.LeavingToo)),
    ];

    public static Character Of(string role) => ByRole[role];

    /// <summary>Signs every required document this person hasn't signed yet, and lets the hourly sync see it.</summary>
    public static async Task SignAsync(World world, Person person)
    {
        await world.AsAsync(person, async services =>
        {
            var progress = await services.GetRequiredService<IConsentService>().GetConsentProgressAsync(person.Id);
            foreach (var version in progress.MissingVersionIds)
            {
                var signed = await services.GetRequiredService<IConsentSubmission>()
                    .SubmitConsentAsync(person.Id, version, explicitConsent: true, "203.0.113.7", Phone);
                World.Require(signed.Success, $"{person.Name} could not sign: {signed.ErrorKey}.");
                await services.GetRequiredService<IOnboardingIntake>().ConsentSignedAsync(person.Id);
            }
        });
        await world.AsAppAsync("SystemTeamSyncJob", services => services.GetRequiredService<ISystemTeamSync>()
            .SyncMembershipForUserAsync(person.Id, SystemTeamType.Volunteers));
    }

    private static async Task JoinAsync(World world, Character who)
    {
        if (who.Standing is Standing.Imported)
        {
            await world.AsAppAsync("Import", async services =>
            {
                var source = who.Number % 3 == 0 ? ContactSource.MailerLite : ContactSource.TicketTailor;
                var added = await services.GetRequiredService<IAccountProvisioningService>()
                    .FindOrCreateUserByEmailAsync(who.Email, displayName: null, source);
                world.Cast.Add(who.Role, new Person(added.UserId!.Value, who.Email, who.Email));
            });
            return;
        }

        var signup = await world.AsVisitorAsync(services => services.GetRequiredService<IAccountProvisioningService>()
            .CompleteSignInLinkSignupAsync(who.Email, who.Burner, who.First, who.Last, who.Language));
        var person = new Person(
            signup.UserId ?? throw new InvalidOperationException($"{who.Burner} could not sign up: {signup.Outcome}."), who.Burner, who.Email);
        world.Cast.Add(who.Role, person);

        await world.AsAsync(person, async services =>
        {
            var saved = await services.GetRequiredService<IProfileEditorService>().SaveProfileAsync(
                person.Id, Profiles.Of(who, world.Today, world.LastGate),
                contactFields: Profiles.Contacts(who), languages: Profiles.Languages(who));
            World.Require(saved.Succeeded, $"{person.Name} could not save their profile: {saved.ErrorKey}.");
            await services.GetRequiredService<IOnboardingIntake>().ProfileSavedAsync(person.Id);
        });

        if (who.Standing is not Standing.NotSigned)
            await SignAsync(world, person);
    }

    /// <summary>The founder gives somebody a seat on the board.</summary>
    public static async Task SeatAsync(World world, string role, string? position)
    {
        var person = world.Cast[role];
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
        await browser.SubmitAsync("/Governance/Board", "form[action$='/Board/Add']", ("userId", $"{person.Id}"));
        if (position is not null)
        {
            await browser.SubmitAsync("/Governance/Board", $"form[action$='Board/Position']:has([value='{person.Id}'])",
                ("position", position));
        }
    }

    public static async Task GiveRoleAsync(World world, string role, string name, string? notes = null, string by = NamedPeople.Founder)
    {
        var browser = await world.BrowseAsync(world.Cast[by]);
        await browser.SubmitAsync($"/Auth/Admin/{world.Cast[role].Id}/Roles/Add", "form[action$='/Roles/Add']",
            ("RoleName", name), ("Notes", notes ?? ""));
    }

    /// <summary>Clears everybody waiting, except whoever was asked a question or has signed nothing yet.</summary>
    private static Task ReviewAsync(World world) => world.AsAsync(world.Cast[NamedPeople.ConsentAdmin], async services =>
    {
        var queue = services.GetRequiredService<IConsentReviewQueueService>();
        await queue.BulkClearAsync([.. Everybody
            .Where(p => p.Role is not NamedPeople.Flagged && p.Standing is Standing.Active or Standing.OldVersion)
            .Select(p => world.Cast.Find(p.Role)?.Id).OfType<Guid>()]);
    });

    private static async Task AskForNameAsync(World world, string role, string first, string last)
    {
        var browser = await world.BrowseAsync(world.Cast[role]);
        await browser.SubmitAsync("/Profile/Me/LegalName", "form[action$='/Me/LegalName']", ("FirstName", first), ("LastName", last));
    }

    /// <summary>For the only request that waits.</summary>
    private static async Task AnswerNameAsync(World world, string answer)
    {
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.ConsentAdmin]);
        await browser.SubmitAsync("/Users/Admin/LegalNames", $"form[action$='/{answer}']");
    }

    private static Task LeaveAsync(World world, string role) => world.AsAsync(world.Cast[role], async services =>
    {
        var asked = await services.GetRequiredService<IAccountDeletionService>().RequestDeletionAsync(world.Cast[role].Id);
        World.Require(asked.Success, $"{world.Cast[role].Name} could not ask for deletion: {asked.ErrorKey}.");
    });
}
