using System.Diagnostics;
using System.Globalization;
using Humans.DemoData.Host;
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
        if (start.IsEmpty)
            return;

        // OrderBy keeps scenes of one moment in the order they are written.
        foreach (var scene in Scenes.Where(s => s.Day <= start.Today).OrderBy(s => s.Day).ThenBy(s => s.Time))
        {
            var watch = Stopwatch.StartNew();
            // Nothing may happen in the future of the person who opens the app.
            world.MoveTo(Instant.Min(world.At(scene.Day, scene.Time), today - Duration.FromMinutes(30)));
            try
            {
                await scene.PlayAsync(world);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"The demo stopped at \"{scene.Name}\": {ex.Message}", ex);
            }

            await Console.Out.WriteLineAsync(string.Create(
                CultureInfo.InvariantCulture, $"  {scene.Day,5} days  {scene.Name} ({watch.Elapsed.TotalSeconds:0.0} s)"));
        }
    }

    /// <summary>The first admin is the one dev sign-in makes: nobody else can hand out that role yet.</summary>
    private static async Task InstallAsync(World world)
    {
        using var browser = world.NewBrowser("The first admin");
        await browser.OpenAsync("/dev/login/admin?returnUrl=/Legal");
    }
}
