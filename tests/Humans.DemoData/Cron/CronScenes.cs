using Humans.Cron.Domain;
using Humans.Cron.Services;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Cron;

/// <summary>
/// The app's own work in the last nights, each job at its real time. Earlier nights are left out: a run is only kept
/// for ninety days, and the jobs that change something in the story have scenes of their own.
/// </summary>
internal static class CronScenes
{
    private const int FirstNight = -75;
    private const int LastNight = -71;

    /// <summary>It checks every sale there ever was, and the pretended ticket shop lists a year.</summary>
    private const string AsksTooMuch = "tickets-checkout-recon";

    public static readonly IReadOnlyList<Scene> All =
    [
        .. Enumerable.Range(FirstNight, LastNight - FirstNight + 1).Select(day =>
            new Scene(day, "The app works through the night", NightAsync) { Time = LocalTime.Midnight }),
        new(LastNight, "A mail run is still busy when the next is due", world => world.AsAppAsync(nameof(CronScenes), services =>
        {
            var job = services.GetRequiredService<CronJobs>().FindRunnable("email-outbox-process")!;
            var runner = services.GetRequiredService<CronRunner>();
            runner.TryStart(job, CronRunTrigger.Schedule);
            runner.TryStart(job, CronRunTrigger.Schedule);
            return Task.CompletedTask;
        })) { Time = new LocalTime(8, 40) },
        new(LastNight, "The founder starts two jobs by hand", async world =>
        {
            var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
            foreach (var job in new[] { "mailerlite-audience-sync", "tickets-forecast" })
            {
                await browser.SubmitAsync($"/Cron/{job}", $"form[action*='/Cron/{job}/RunNow']");
                await world.FinishRunsAsync();
            }
        }) { Time = new LocalTime(9, 20) },
    ];

    /// <summary>Whatever falls due before seven, and once the jobs that run all day.</summary>
    private static async Task NightAsync(World world)
    {
        var midnight = world.Now;
        var morning = midnight + Duration.FromHours(7);
        var due = await world.AsVisitorAsync(services => Task.FromResult(services.GetRequiredService<CronJobs>().All
            .Where(job => job.State == CronJobState.Scheduled && !string.Equals(job.Id, AsksTooMuch, StringComparison.Ordinal))
            .Select(job => (job.Id, At: job.Timing(midnight, World.Zone).Cadence == CronCadence.Often ? morning : job.NextAfter(midnight)))
            .Where(job => job.At <= morning)
            .OrderBy(job => job.At).ThenBy(job => job.Id, StringComparer.Ordinal)
            .ToList()));
        foreach (var (id, at) in due)
        {
            world.MoveTo(Instant.Max(at!.Value, world.Now));
            await world.TryJobAsync(id);
        }
    }
}
