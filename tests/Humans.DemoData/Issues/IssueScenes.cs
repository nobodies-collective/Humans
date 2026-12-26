using System.Globalization;
using Humans.DemoData.Telling;
using Humans.Issues.Contracts;
using Humans.Issues.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Issues;

/// <summary>People say what is broken, and whoever looks after that part of the app answers.</summary>
internal static class IssueScenes
{
    public static readonly IReadOnlyList<Scene> All =
    [
        .. IssuePlans.All.Select((plan, i) => new Scene(plan.Day, "Somebody reports something", world => ReportAsync(world, plan)) { Time = new LocalTime(9, 30).PlusMinutes(i * 41) }),
        .. IssuePlans.All.SelectMany(plan => plan.Steps.Select((step, i) =>
            new Scene(step.Day, "Somebody answers a report", world => PlayAsync(world, plan, step)) { Time = new LocalTime(20, 0).PlusMinutes(i * 9) })),
    ];

    /// <summary>The button at the bottom of every page sends the page and the phone along, which takes a script.</summary>
    private static Task ReportAsync(World world, IssuePlan plan) => world.AsAsync(world.Cast[plan.Who], async services =>
    {
        const string phone = "Mozilla/5.0 (Linux; Android 15) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Mobile Safari/537.36";
        using var picture = new MemoryStream(plan.HasPicture ? PhonePicture.Draw(plan.Title.Length) : []);
        var screenshot = plan.HasPicture
            ? new FormFile(picture, 0, picture.Length, "Screenshot", "screenshot.png") { Headers = new HeaderDictionary(), ContentType = "image/png" }
            : null;
        var issues = services.GetRequiredService<IIssuesService>();
        var sent = await issues.SubmitIssueAsync(
            plan.Kind, plan.Title, plan.Text, plan.Area, $"https://localhost{plan.Page}", phone, additionalContext: null, screenshot, plan.Due is { } due ? world.Gate.PlusDays(due) : null);
        World.Require(sent.ErrorKey is null, $"{plan.Title} was refused: {sent.ErrorKey}.");

        var own = await issues.GetIssueListAsync(new IssueListFilter(ReporterUserId: world.Cast[plan.Who].Id));
        world.Cast.Add(KeyOf(plan), own.Single(i => string.Equals(i.Title, plan.Title, StringComparison.Ordinal)).Id);
    });

    private static async Task PlayAsync(World world, IssuePlan plan, Step step)
    {
        var (form, field, value) = step switch
        {
            Say say => ("Comments", "Content", say.Text),
            Mark mark => ("Status", "Status", $"{mark.Status}"),
            Give give => ("Assignee", "AssigneeUserId", $"{world.Cast[give.To].Id}"),
            Pass pass => ("Section", "Section", pass.Area),
            Tie tie => ("GitHubIssue", "GitHubIssueNumber", tie.Number.ToString(CultureInfo.InvariantCulture)),
            _ => throw new InvalidOperationException($"Nobody knows how to play {step}."),
        };
        (string, string)[] fields = step is Say { Closes: true } ? [(field, value), ("ResolveOnPost", "true")] : [(field, value)];

        var browser = await world.BrowseAsync(world.Cast[step.Who]);
        // The list loads one issue into itself with a script; this is what it loads.
        await browser.SubmitAsync($"/Issues/{world.Cast.Id(KeyOf(plan))}?partial=true", $"form[action$='/{form}']", fields);
    }

    private static string KeyOf(IssuePlan plan) => $"issue:{plan.Title}";
}
