using System.Globalization;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using NodaTime;
using NodaTime.Text;

namespace Humans.DemoData.Events;

/// <summary>Four events: a small first one, last year's, the one everybody is working on, and next year's.</summary>
internal static class EventScenes
{
    public const string First = "event:first";
    public const string LastYear = "event:last-year";
    public const string ThisYear = "event:this-year";
    public const string NextYear = "event:next-year";

    public static readonly IReadOnlyList<Scene> All =
    [
        new(-798, "The first event is planned", async world => await PlanAsync(world, First,
            world.Gate.PlusYears(-2), "Embers", build: -5, end: 2, strike: 4, isActive: true)),

        new(-660, "Last year's event is planned", async world =>
        {
            await PlanAsync(world, LastYear, world.LastGate, "Elsewhere", build: -21, end: 6, strike: 13, isActive: false);
            await ActivateAsync(world, LastYear);
        }),

        new(-300, "This year's event is planned", async world =>
        {
            await PlanAsync(world, ThisYear, world.Gate, "Elsewhere", build: -25, end: 6, strike: 14, isActive: false,
                ("EarlyEntryCapacityJson", """{"-14": 40, "-7": 90, "-3": 160}"""),
                ("BarriosEarlyEntryAllocationJson", """{"-7": 30, "-3": 60}"""),
                ("EarlyEntryStartOffset", "-14"),
                ("EarlyEntryClose", InstantPattern.ExtendedIso.Format(world.At(-10, new LocalTime(20, 0)))));
            await ActivateAsync(world, ThisYear);
        }),

        new(-100, "Next year's dates are pencilled in", world => PlanAsync(world, NextYear,
            world.Gate.PlusYears(1), "Elsewhere", build: -25, end: 6, strike: 14, isActive: false)),
    ];

    private static async Task PlanAsync(
        World world, string key, LocalDate gate, string name, int build, int end, int strike, bool isActive,
        params (string, string)[] more)
    {
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
        var saved = await browser.SubmitAsync("/Settings?event=new", "form[action='/Settings/Admin']",
        [
            ("EventName", string.Create(CultureInfo.InvariantCulture, $"{name} {gate.Year}")),
            ("GateOpeningDate", LocalDatePattern.Iso.Format(gate)),
            ("BuildStartOffset", build.ToString(CultureInfo.InvariantCulture)),
            ("EventEndOffset", end.ToString(CultureInfo.InvariantCulture)),
            ("StrikeEndOffset", strike.ToString(CultureInfo.InvariantCulture)),
            ("IsActive", isActive ? "true" : "false"),
            .. more,
        ]);
        world.Cast.Add(key, Guid.Parse(saved.QuerySelector("form[action='/Settings/Admin'] [name=Id]")!.GetAttribute("value")!));
    }

    private static async Task ActivateAsync(World world, string key)
    {
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
        await browser.SubmitAsync("/Settings", $"form[action$='/Activate/{world.Cast.Id(key)}']");
    }
}
