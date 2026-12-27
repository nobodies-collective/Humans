using System.Diagnostics;
using System.Globalization;
using Humans.DemoData.Agent;
using Humans.DemoData.Auth;
using Humans.DemoData.Backdoor;
using Humans.DemoData.Barrios;
using Humans.DemoData.Budget;
using Humans.DemoData.Calendar;
using Humans.DemoData.Campaigns;
using Humans.DemoData.Cantina;
using Humans.DemoData.Cron;
using Humans.DemoData.EarlyEntry;
using Humans.DemoData.Email;
using Humans.DemoData.Events;
using Humans.DemoData.Expenses;
using Humans.DemoData.Finance;
using Humans.DemoData.Governance;
using Humans.DemoData.Grants;
using Humans.DemoData.Host;
using Humans.DemoData.Issues;
using Humans.DemoData.Legal;
using Humans.DemoData.Map;
using Humans.DemoData.Notifications;
using Humans.DemoData.People;
using Humans.DemoData.Preapprovals;
using Humans.DemoData.Programme;
using Humans.DemoData.Rides;
using Humans.DemoData.Roles;
using Humans.DemoData.Settings;
using Humans.DemoData.Shifts;
using Humans.DemoData.Store;
using Humans.DemoData.Surveys;
using Humans.DemoData.Tasks;
using Humans.DemoData.Teams;
using Humans.DemoData.Tickets;
using Humans.DemoData.Workgroups;
using Humans.Development.Services;
using NodaTime;
using NodaTime.Testing;

namespace Humans.DemoData.Telling;

/// <summary>Everything that happens, in the order it happens. An area adds its scenes to <see cref="Scenes"/>.</summary>
internal static class Story
{
    /// <summary>The app was installed two years and a bit before this year's gate opening.</summary>
    private const int Installed = -800;

    private static readonly IReadOnlyList<Scene> Scenes =
    [
        .. PeopleScenes.All,
        .. LegalScenes.All,
        .. EventScenes.All,
        .. TeamScenes.All,
        .. GoogleScenes.All,
        .. ShiftScenes.All,
        .. CantinaScenes.All,
        .. TicketScenes.All,
        .. BudgetScenes.All,
        .. BarrioScenes.All,
        .. MapScenes.All,
        .. RideScenes.All,
        .. CalendarScenes.All,
        .. EarlyEntryScenes.All,
        .. ProgrammeScenes.All,
        .. StoreScenes.All,
        .. FinanceScenes.All,
        .. GrantScenes.All,
        .. PreapprovalScenes.All,
        .. ExpenseScenes.All,
        .. PayoutScenes.All,
        .. GovernanceScenes.All,
        .. RoleScenes.All,
        .. AuthScenes.All,
        .. SettingsScenes.All,
        .. WorkgroupScenes.All,
        .. TaskScenes.All,
        .. SurveyScenes.All,
        .. CampaignScenes.All,
        .. IssueScenes.All,
        .. AgentScenes.All,
        .. BackdoorScenes.All,
        .. EmailScenes.All,
        .. NotificationScenes.All,
        .. CronScenes.All,
    ];

    public static async Task TellAsync(string connectionString, DemoFiles files, StartingCase start)
    {
        var today = SystemClock.Instance.GetCurrentInstant();
        var gate = today.InZone(World.Zone).Date.PlusDays(-start.Today);
        // Each reading is a millisecond later, so things made one after another also sort that way.
        var clock = new FakeClock(
            gate.PlusDays(start.IsEmpty ? start.Today : Installed).AtStartOfDayInZone(World.Zone).ToInstant(),
            Duration.FromMilliseconds(1));

        var legal = new PretendLegalRepository();
        await using var app = new DemoApp(connectionString, files, legal, clock);
        using var world = new World(app, clock, gate, legal);

        await InstallAsync(world);
        if (!start.IsEmpty)
            await PlayAsync(world, start.Today, today);
        await world.Cast.SaveAsync(files);
    }

    private static async Task PlayAsync(World world, int until, Instant today)
    {
        var watch = Stopwatch.StartNew();
        var told = new HashSet<string>(StringComparer.Ordinal);
        int? day = null;
        // OrderBy keeps scenes of one moment in the order they are written.
        foreach (var scene in Scenes.Where(s => s.Day <= until).OrderBy(s => s.Day).ThenBy(s => s.Time))
        {
            if (day is not null && day != scene.Day)
                await world.RunJobAsync("email-outbox-process");
            day = scene.Day;
            if (told.Add(scene.Name))
                await Console.Out.WriteLineAsync(string.Create(CultureInfo.InvariantCulture, $"  {scene.Day,5} days  {scene.Name}"));
            // Nothing may happen in the future of the person who opens the app.
            world.MoveTo(Instant.Min(world.At(scene.Day, scene.Time), today - Duration.FromMinutes(30)));
            try
            {
                await scene.PlayAsync(world);
                world.RequireAnswered();
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"The demo stopped at \"{scene.Name}\" ({scene.Day} days): {ex.Message}", ex);
            }
        }

        await Console.Out.WriteLineAsync(string.Create(CultureInfo.InvariantCulture, $"Two years told in {watch.Elapsed.TotalSeconds:0} seconds."));
    }

    /// <summary>The first admin is the one dev sign-in makes: nobody else can hand out that role yet.</summary>
    private static async Task InstallAsync(World world)
    {
        using var browser = world.NewBrowser("The first admin");
        await browser.OpenAsync("/dev/login/admin?returnUrl=/Legal");
        world.Cast.Add(NamedPeople.Installer, new Person(DevPersonaSeeder.PersonaGuid("admin"), "The first admin", "dev-admin@localhost"));
    }
}
