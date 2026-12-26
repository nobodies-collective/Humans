using System.Text.Json;
using System.Text.Json.Serialization;
using Humans.Base.Extensions;
using Humans.DemoData.Barrios;
using Humans.DemoData.Host;
using Humans.DemoData.People;
using Humans.DemoData.Telling;

namespace Humans.DemoData.Pages;

/// <summary>
/// What a tool that opens pages reads: where the demo is, who is in it, and every page with somebody who may see it.
/// <paramref name="People"/> and the ids in <paramref name="Things"/> go by the name the story gave them, people also by
/// their <see cref="Jobs"/>. A check that changes data must not use a demo that <paramref name="IsKept"/>: people look
/// around in it.
/// </summary>
internal sealed record PageList(string Url, bool IsKept, IReadOnlyList<string> Cultures, IReadOnlyDictionary<string, Person> People,
    IReadOnlyDictionary<string, Guid> Things, IReadOnlyList<DemoPage> Pages, IReadOnlyList<PageGap> Gaps)
{
    /// <summary>What a job is called in the app, for whoever doesn't know who has it in the story.</summary>
    private static readonly IReadOnlyDictionary<string, string> Jobs = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["admin"] = NamedPeople.Founder,
        ["board"] = NamedPeople.Chair,
        ["coordinator"] = "gate-lead",
        ["finance-admin"] = NamedPeople.Treasurer,
        ["users-admin"] = NamedPeople.ConsentAdmin,
        ["surveys-admin"] = "consent-lead",
        ["city-planning"] = NamedPeople.MapMaker,
        ["barrio-lead"] = BarrioPlans.All.Single(b => b.Key is BarrioPlans.Siesta).Lead,
        ["barrio-second-lead"] = BarrioPlans.All.Single(b => b.Key is BarrioPlans.Siesta).Second!,
    };

    private static readonly JsonSerializerOptions Format = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static async Task WriteAsync(string file, DemoApp app, string url, Cast cast, bool isKept)
    {
        var catalog = await PageCatalog.ReadAsync(app, cast);
        var people = new Dictionary<string, Person>(cast.ByRole, StringComparer.Ordinal);
        // A new install has only its first admin.
        foreach (var (job, role) in Jobs)
        {
            if (cast.Find(role) is { } person)
                people.TryAdd(job, person);
        }

        people.TryAdd("admin", cast[NamedPeople.Installer]);
        var list = new PageList(url, isKept, CultureCatalog.SupportedCultureCodes, people, cast.Things, catalog.Pages, catalog.Gaps);
        // Whoever waits for this file must never read half of it.
        var unfinished = file + ".part";
        await File.WriteAllTextAsync(unfinished, JsonSerializer.Serialize(list, Format));
        File.Move(unfinished, file, overwrite: true);
    }
}
