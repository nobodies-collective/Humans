using AwesomeAssertions;
using Humans.Base.Authorization;
using Humans.Base.Constants;
using Humans.DemoData.Telling;
using Humans.Integration.Tests.Infrastructure;
using Humans.Teams.Contracts;
using Humans.Teams.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Humans.Integration.Tests.Gdpr;

/// <summary>What the rest of the app does with someone who asked for deletion and is still waiting for it.</summary>
public class DeletionRequestTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private const string BarrioLead = "barrio-1-lead";
    private const string MyData = "/Consent/MyData";
    private static readonly Guid[] TheirTeams = [SystemTeamIds.Volunteers, SystemTeamIds.BarrioLeads];

    [HumansFact(Timeout = 60000)]
    public async Task HourlyTeamSync_DeletionPending_AddsToNoTeam()
    {
        var userId = await SeedBarrioLeadAsync();
        using var browser = await SignInAsync();

        await browser.SubmitAsync(MyData, "form[action='/Gdpr/RequestDeletion']");
        (await TeamsOfAsync(userId)).Should().BeEmpty("asking for deletion ends every team at once");
        await SyncTeamsAsync();

        (await TeamsOfAsync(userId)).Should().BeEmpty("the sync must not undo that");
    }

    [HumansFact(Timeout = 60000)]
    public async Task HourlyTeamSync_DeletionCancelled_AddsBack()
    {
        var userId = await SeedBarrioLeadAsync();
        using var browser = await SignInAsync();
        await browser.SubmitAsync(MyData, "form[action='/Gdpr/RequestDeletion']");
        await SyncTeamsAsync();

        await browser.SubmitAsync(MyData, "form[action='/Gdpr/Deletion/Cancel']");
        await SyncTeamsAsync();

        (await TeamsOfAsync(userId)).Should().BeEquivalentTo(TheirTeams, "the ordinary admission rules apply again");
    }

    private async Task<Guid> SeedBarrioLeadAsync()
    {
        await Factory.SeedActiveEventAsync();
        var userId = await Factory.SignInAsFullyOnboardedAsync(Client, BarrioLead);
        Factory.ClientOptions.AllowAutoRedirect = false;
        await SyncTeamsAsync();
        (await TeamsOfAsync(userId)).Should().BeEquivalentTo(TheirTeams);
        return userId;
    }

    private async Task<Browser> SignInAsync()
    {
        var browser = new Browser(Factory.CreateClient(), BarrioLead);
        await browser.OpenAsync($"/dev/login/{BarrioLead}?returnUrl=/Legal");
        return browser;
    }

    private async Task SyncTeamsAsync()
    {
        using var scope = Factory.Services.CreateScope();
        using var caller = scope.ServiceProvider.GetRequiredService<ISystemCallerScope>().Enter("SystemTeamSyncJob");
        await scope.ServiceProvider.GetRequiredService<ISystemTeamSync>().ExecuteAsync();
    }

    private async Task<List<Guid>> TeamsOfAsync(Guid userId)
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<TeamsDbContext>().TeamMembers
            .Where(m => m.UserId == userId && m.LeftAt == null).Select(m => m.TeamId).ToListAsync();
    }
}
