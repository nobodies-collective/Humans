using Humans.Base.Constants;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Humans.Google.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Humans.DemoData.Teams;

/// <summary>
/// Teams get their Google group. Without a key the app's own stand-in for Google answers, and it finds any group it is
/// asked for. The app links groups when it talks to the real Google, so there is no form for this.
/// </summary>
internal static class GoogleScenes
{
    public static readonly IReadOnlyList<Scene> All =
    [
        .. TeamPlans.All.Where(team => team.Group is not null)
            .Select(team => new Scene(-470, "Teams get their Google group", world => LinkAsync(world, team))),
    ];

    private static async Task LinkAsync(World world, TeamPlan team)
    {
        var link = await world.AsAsync(world.Cast[NamedPeople.TeamsAdmin], services => services.GetRequiredService<ITeamResourceManagement>()
            .LinkGroupAsync(world.Cast.Id(team.Key), $"{team.Group}@{DomainConstants.GoogleGroupDomain}"));
        World.Require(link.Success, link.ErrorMessage ?? team.Name);
    }
}
