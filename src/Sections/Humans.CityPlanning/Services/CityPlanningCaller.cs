using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Camps.Contracts;
using Humans.CityPlanning.Contracts;
using Humans.Teams.Contracts;
using Microsoft.Extensions.Options;

namespace Humans.CityPlanning.Services;

/// <summary>Who the caller is to City Planning: a map admin (Admin, Camps Admin, the city-planning team) or not.</summary>
internal sealed class CityPlanningCaller(
    ICurrentUserContext caller,
    ISystemRoleService roles,
    ITeamService teams,
    IOptions<CityPlanningOptions> options)
{
    public async Task<bool> IsMapAdminAsync(CancellationToken ct = default) =>
        caller.UserId is { } userId && await IsMapAdminAsync(userId, ct);

    public Task<Guid> RequireMapAdminAsync(CancellationToken ct = default) =>
        RequireMapAdminAsync(caller.RequireUserId(), ct);

    internal async Task<Guid> RequireMapAdminAsync(Guid userId, CancellationToken ct)
    {
        if (!await IsMapAdminAsync(userId, ct))
            throw new AccessDeniedException("Only a map admin does this.");
        return userId;
    }

    public Guid RequireUserId() => caller.RequireUserId();

    public async Task<bool> IsTeamMemberAsync(Guid userId, CancellationToken ct = default)
    {
        // Both sides lower-cased, so case never decides. No configured slug means no exemption, not a blanket one.
        var configuredSlug = options.Value.CityPlanningTeamSlug;
        if (string.IsNullOrWhiteSpace(configuredSlug)) return false;

        var normalizedSlug = configuredSlug.ToLowerInvariant();
        var team = (await teams.GetTeamsAsync(ct)).Values
            .FirstOrDefault(t =>
                string.Equals(t.Slug.ToLowerInvariant(), normalizedSlug, StringComparison.Ordinal) ||
                string.Equals(t.CustomSlug?.ToLowerInvariant(), normalizedSlug, StringComparison.Ordinal));
        return team is { IsActive: true } && team.Members.Any(m => m.UserId == userId);
    }

    private async Task<bool> IsMapAdminAsync(Guid userId, CancellationToken ct) =>
        await roles.IsUserAdminAsync(userId, ct)
        || await roles.HasActiveRoleAsync(userId, CampsRoles.CampsAdmin, ct)
        || await IsTeamMemberAsync(userId, ct);
}
