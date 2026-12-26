using System.Globalization;
using Humans.Base.Constants;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using NodaTime;

namespace Humans.DemoData.Legal;

/// <summary>
/// Three documents every volunteer signs. Two change later: the first change caught up with somebody who never signed
/// it, the second is so recent that a few people still have time.
/// </summary>
internal static class LegalScenes
{
    private const int NewConduct = -110;
    private const int NewPrivacy = -76;

    public static readonly IReadOnlyList<Scene> All =
    [
        new(-799, "The first documents are published", async world =>
        {
            await AddAsync(world, "Volunteer agreement", LegalTexts.Agreement, graceDays: 14);
            await AddAsync(world, "Code of conduct", LegalTexts.Conduct, graceDays: 14);
            await AddAsync(world, "Privacy policy", LegalTexts.Privacy, graceDays: 21);
            await PeopleScenes.SignAsync(world, world.Cast[NamedPeople.Founder]);
        }) { Time = new LocalTime(23, 0) },

        new(NewConduct, "The code of conduct changes", world => ChangeAsync(world, "Code of conduct", LegalTexts.NewConduct)),
        .. SignAgain(NewConduct, except: []),

        new(NewPrivacy, "The privacy policy changes", world => ChangeAsync(world, "Privacy policy", LegalTexts.NewPrivacy)),
        .. SignAgain(NewPrivacy, except: [NamedPeople.Leaving, .. PeopleScenes.Everybody.Where(p => p.Standing is Standing.OldVersion).Select(p => p.Role)]),
    ];

    /// <summary>Within a few days everybody who was there before the change signs it, except who never signs anything.</summary>
    private static IEnumerable<Scene> SignAgain(int published, string[] except) => PeopleScenes.Everybody
        .Where(p => p.Joined < published && p.Standing is Standing.Active or Standing.OldVersion)
        .Where(p => p.Role is not (NamedPeople.FormerOrganiser or NamedPeople.Suspended or NamedPeople.Rejected or NamedPeople.SecondAccount or NamedPeople.Gone))
        .Where(p => !except.Contains(p.Role, StringComparer.Ordinal))
        .Select((p, i) => new Scene(published + 1 + i % 5, "People sign the new version", world => PeopleScenes.SignAsync(world, world.Cast[p.Role]))
        {
            Time = new LocalTime(9, 0).PlusMinutes(i * 41 % 720),
        });

    private static async Task AddAsync(World world, string name, LegalText text, int graceDays)
    {
        text.Publish(world.Legal);
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
        await browser.SubmitAsync("/Legal/Admin/Documents/Create", "form[action$='/Documents/Create']",
            ("Name", name), ("TeamId", $"{SystemTeamIds.Volunteers}"), ("GitHubFolderPath", text.Folder),
            ("GracePeriodDays", graceDays.ToString(CultureInfo.InvariantCulture)), ("IsRequired", "true"), ("IsActive", "true"));
    }

    private static async Task ChangeAsync(World world, string name, LegalText text)
    {
        text.Publish(world.Legal);
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
        var list = await browser.OpenAsync("/Legal/Admin/Documents");
        var row = list.QuerySelectorAll("tr").Single(r => r.TextContent.Contains(name, StringComparison.Ordinal));
        var edit = row.QuerySelector("a[href$='/Edit']")!.GetAttribute("href")!;
        await browser.SubmitAsync(edit, "form[action$='/Sync']");
    }
}
