using Humans.Permissions.Contracts;
using Humans.Users.Contracts;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace Humans.Camps.Authorization;

internal sealed class CampAuthorizationHandler(
    ICampService campService, IUserService users, IPermissionService permissions)
    : AuthorizationHandler<CampOperationRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, CampOperationRequirement requirement)
    {
        var resourceCamp = context.Resource as CampInfo;
        var campId = context.Resource switch
        {
            CampInfo campInfo => campInfo.Id,
            Camp campEntity => campEntity.Id,
            Guid id => id,
            _ => (Guid?)null,
        };

        if (campId is null)
            return;

        // Camp.Manage: a camp's leads hold it on their camp, Camps Admin and Admin on every camp.
        if (string.Equals(requirement.OperationName, nameof(CampOperationRequirement.Manage), StringComparison.Ordinal))
        {
            if (await permissions.HasAsync(CampsPermissions.Manage, CampOwner.Of(campId.Value)))
                context.Succeed(requirement);
            return;
        }

        if (CampsRoles.IsCampsAdmin(context.User))
        {
            context.Succeed(requirement);
            return;
        }

        var userIdClaim = context.User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim is null || !Guid.TryParse(userIdClaim.Value, out var userId))
            return;

        if (!string.Equals(requirement.OperationName, nameof(CampOperationRequirement.SubmitEvent), StringComparison.Ordinal))
            return;

        var viewer = await users.GetUserInfoAsync(userId);
        if (viewer is null) return;
        userId = viewer.Id;

        var camp = resourceCamp ?? await GetActiveEventCampAsync(campId.Value);
        if (camp?.IsEventManager(userId) == true)
            context.Succeed(requirement);
    }

    private async Task<CampInfo?> GetActiveEventCampAsync(Guid campId)
    {
        var activeEventId = (await campService.GetSettingsAsync()).ActiveEventSettingsId;
        return activeEventId is { } eventId
            ? (await campService.GetCampsForEventAsync(eventId)).FirstOrDefault(c => c.Id == campId)
            : null;
    }
}
