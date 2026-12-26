using Humans.Auth.Services;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Microsoft.Extensions.DependencyInjection;

namespace Humans.DemoData.Auth;

/// <summary>
/// Admin roles change hands: some people helped for one event, or handed their job to somebody else. What a role may do
/// besides its own area is up to the founder.
/// </summary>
internal static class AuthScenes
{
    public static readonly IReadOnlyList<Scene> All =
    [
        new(-640, "Somebody looks after the task lists", world => PeopleScenes.GiveRoleAsync(world, "production-lead", "TasksAdmin", "Until the first event is over")),
        new(-505, "Somebody else takes the task lists", async world =>
        {
            await RevokeAsync(world, "production-lead", "TasksAdmin", "Trucks and task lists were too much for one person.");
            await PeopleScenes.GiveRoleAsync(world, "site-lead", "TasksAdmin");
        }),
        new(-480, "Somebody looks after the surveys", world => PeopleScenes.GiveRoleAsync(world, "consent-lead", "SurveysAdmin")),
        new(-385, "The gate gets help with the shifts", world => PeopleScenes.GiveRoleAsync(world, "gate-lead", "ShiftsAdmin", "Only during the event")),
        new(-352, "The help with the shifts ends", world => RevokeAsync(world, "gate-lead", "ShiftsAdmin", "The event is over. Thank you!")),

        new(-478, "The founder decides what roles may do", world => world.AsAsync(world.Cast[NamedPeople.Founder], async services =>
        {
            var roles = services.GetRequiredService<ISystemRoleManagement>();
            await AllowAsync(roles, "TeamsAdmin", "Google.Manage", "Tasks.Manage");
            await AllowAsync(roles, "ShiftsAdmin", "EarlyEntry.View", "Tasks.Manage");
            await AllowAsync(roles, "TicketsAdmin", "EarlyEntry.View");
        })),
    ];

    private static async Task RevokeAsync(World world, string role, string name, string notes)
    {
        var person = world.Cast[role].Id;
        var held = await world.AsAsync(world.Cast[NamedPeople.Founder], async services =>
            (await services.GetRequiredService<ISystemRoleManagement>().GetByUserIdAsync(person))
            .Single(r => string.Equals(r.RoleName, name, StringComparison.Ordinal) && r.IsActive(world.Now)));
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
        await browser.SubmitAsync($"/Users/Admin/{person}", $"form[action$='/Roles/{held.Id}/Revoke']", ("notes", notes));
    }

    private static async Task AllowAsync(ISystemRoleManagement roles, string role, params string[] keys) =>
        World.Require(await roles.SetRolePermissionsAsync(role, keys), $"{role} could not get {string.Join(", ", keys)}.");
}
