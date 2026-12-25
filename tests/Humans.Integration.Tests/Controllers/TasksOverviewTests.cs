using System.Net;
using AwesomeAssertions;
using Humans.Integration.Tests.Infrastructure;
using Humans.Tasks.Domain;
using Humans.Teams.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Humans.Integration.Tests.Controllers;

public sealed class TasksOverviewTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private const string TeamPage = "/Tasks/Team/dev-test-department";
    private const string Overview = "/Tasks/Admin";

    [HumansFact(Timeout = 60000)]
    public async Task Overview_TeamManager_IsRefused()
    {
        await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Coordinator);
        await AddBlockedTaskAsync();
        using var board = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await Factory.SignInAsFullyOnboardedAsync(board, DevPersona.Board);

        using var refused = await Client.GetAsync(Overview);

        refused.Headers.Location!.AbsolutePath.Should().Be("/Account/AccessDenied", "managing a team is not managing them all");
        (await board.GetStringAsync(Overview)).Should().Contain("Hidden groundwork").And.Contain("No permit yet");
    }

    /// <summary>The coordinator writes a hidden task for their own team and marks it blocked.</summary>
    private async Task AddBlockedTaskAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var team = (await scope.ServiceProvider.GetRequiredService<ITeamService>().GetTeamBySlugAsync("dev-test-department"))!;
        using var added = await Client.PostFormAsync(TeamPage, $"{TeamPage}/Add",
            ("TeamId", $"{team.Id}"), ("Title", "Hidden groundwork"), ("StartRelative", "false"), ("DueRelative", "false"),
            ("Priority", "Important"), ("SlotCount", "1"), ("NeedsApproval", "false"), ("IsHidden", "true"));
        added.StatusCode.Should().Be(HttpStatusCode.Found, "a coordinator manages their own team's tasks (Tasks-4)");
        var task = added.Headers.Location!.OriginalString;
        using var blocked = await Client.PostFormAsync(task, $"{task}/Status",
            ("Status", nameof(TaskItemStatus.Blocked)), ("BlockedNote", "No permit yet"));
        blocked.StatusCode.Should().Be(HttpStatusCode.Found);
    }
}
