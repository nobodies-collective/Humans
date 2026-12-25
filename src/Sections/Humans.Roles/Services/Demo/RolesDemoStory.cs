using Humans.Base.Authorization;
using Humans.Base.Demo;
using Humans.Roles.Contracts;

namespace Humans.Roles.Services.Demo;

/// <summary>
/// Roles on the demo departments beside the coordinator roles Teams' story makes: open places of every priority, full
/// roles, every period, a private role, one with its own link, one that carries a permission and one with only a name.
/// None has an email address, since that would make a Google Group.
/// </summary>
internal sealed class RolesDemoStory(IRoleService roles, IRoleDemoWrites writes) : IDemoStory
{
    private const string RoleKeyPrefix = "roles:role:";

    // As in Teams' TeamOwner and TeamsDemo. Roles knows its owners only through IRoleOwner and references no owner's section.
    private const string TeamKind = "Team";
    private const string TeamKeyPrefix = "teams:team:";

    public DemoStoryKey Key => new("roles");

    public IReadOnlyList<DemoStoryKey> After => [new("teams")];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        var teams = await world.MadeAsync(TeamKeyPrefix, ct);
        var crowd = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        foreach (var spec in Specs)
            if (teams.TryGetValue($"{TeamKeyPrefix}{spec.Team}", out var teamId))
                await world.EnsureAsync($"{RoleKeyPrefix}{spec.Team}:{spec.Slug}",
                    async (id, token) => (await roles.GetRolesAsync(token)).Any(r => r.Id == id),
                    (_, token) => MakeAsync(spec, new Owner(TeamKind, teamId), crowd, world.ActorUserId, token), ct);
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        var existing = (await roles.GetRolesAsync(ct)).Select(r => r.Id).ToHashSet();
        foreach (var (key, id) in await world.MadeAsync(RoleKeyPrefix, ct))
        {
            var result = existing.Contains(id) ? await writes.DeleteAsync(id, world.ActorUserId, ct) : new RoleResult();
            if (result.Succeeded)
                await world.MarkRetiredAsync(key, ct);
            else
                await world.MarkLeftBehindAsync(key, $"deleting refused: {result.Refusal}", ct);
        }
    }

    /// <summary>Finds the role by name first, so a run cut off between the role and its holders goes on with it.</summary>
    private async Task<Guid> MakeAsync(
        Spec spec, Owner owner, IReadOnlyDictionary<string, Guid> crowd, Guid actorUserId, CancellationToken ct)
    {
        var role = (await roles.GetRolesAsync(ct)).FirstOrDefault(r => r.Owner == owner
                && string.Equals(r.Name, spec.Input.Name, StringComparison.OrdinalIgnoreCase))
            ?? Require(await writes.CreateAsync(owner, spec.Input, actorUserId, ct), spec);
        foreach (var number in spec.Holders)
            if (crowd.TryGetValue(DemoCast.HumanKey(number), out var userId) && role.Holders.All(h => h.UserId != userId))
                role = Require(await writes.AssignAsync(role.Id, userId, actorUserId, ct), spec);
        return role.Id;
    }

    private static RoleInfo Require(RoleResult result, Spec spec) =>
        result.Role ?? throw new InvalidOperationException($"Could not make demo role {spec.Input.Name}: {result.Refusal}");

    private sealed record Spec(string Team, string Slug, RoleInput Input, params int[] Holders);

    private static readonly IReadOnlyList<Spec> Specs =
    [
        new("gate", "radio-operator", Input("Radio operator", RolePeriod.Event,
            [SlotPriority.Critical, SlotPriority.Critical, SlotPriority.Important], 24,
            "Keeps the gate in touch with the rest of the site: logs every call, passes it on and knows who is on duty.")),
        new("gate", "gate-lead", Input("Gate lead", RolePeriod.Event, [SlotPriority.Critical, SlotPriority.Important], 40,
            "Runs the gate for a day at a time. Settles what the crew cannot, and hands over in writing."), 61),
        new("power", "night-electrician", Input("Night electrician", RolePeriod.Build,
            [SlotPriority.Important, SlotPriority.NiceToHave], 35, "On call after dark while the grid goes up."), 62),
        new("power", "generator-planner", Input("Generator planner", RolePeriod.YearRound, [SlotPriority.Critical], 80,
            "Collects what every barrio and team needs, sizes the generators and orders the fuel."), 63),
        new("site-operations", "shift-planner", Input("Shift planner", RolePeriod.YearRound,
            [SlotPriority.Important, SlotPriority.Important], 60, "Plans the department's shifts and keeps them filled.")
            with { PermissionKeys = ["Shifts.Manage"], }, 64, 66),
        new("site-operations", "strike-lead", Input("Strike lead", RolePeriod.Strike, [SlotPriority.Critical], 50,
            "Leaves the site as we found it. Leads the last crew on the land, from the first tent down to the final sweep.")),
        new("participant-wellness", "listening-post", Input("Listening post", RolePeriod.Event, [], 16,
            "Takes calls about people having a hard time. Kept private so nobody is approached directly.", slots: 4)
            with { IsPublic = false, }, 67, 68),
        new("ice-and-water", "tap-inspector", Input("Drinking water and tap inspector", RolePeriod.Event,
            [SlotPriority.NiceToHave], 8, "Tests the taps every morning and writes the result on the board next to them.")
            with { CustomSlug = "taps", }),
        new("production-logistics", "truck-booker", Input("Truck booker", RolePeriod.YearRound, [], null, null, slots: 1)),
    ];

    private static RoleInput Input(
        string name, RolePeriod period, IReadOnlyList<SlotPriority> priorities, int? hours, string? description, int? slots = null) =>
        new(name, CustomSlug: null, description, slots ?? priorities.Count, priorities, SortOrder: 10, period, hours,
            IsPublic: true, IsCoordinator: false, PermissionKeys: []);
}
