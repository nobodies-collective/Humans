using Humans.Base.Extensions;
using Humans.Base.Constants;
using Humans.Workgroups.Services;
using Microsoft.AspNetCore.Authorization;

namespace Humans.Workgroups.Authorization;

internal sealed class WorkgroupAuthorizationHandler
    : AuthorizationHandler<WorkgroupOperationRequirement, WorkgroupInfo>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        WorkgroupOperationRequirement requirement,
        WorkgroupInfo resource)
    {
        var isAdmin = context.User.IsInRole(RoleNames.Admin) || context.User.IsInRole(RoleNames.Board);

        if (requirement == WorkgroupOperationRequirement.Administer
            || (requirement == WorkgroupOperationRequirement.ManageMembership && isAdmin))
        {
            if (isAdmin)
                context.Succeed(requirement);
            return;
        }

        if (requirement == WorkgroupOperationRequirement.Read)
        {
            if (context.User.Identity?.IsAuthenticated == true)
                context.Succeed(requirement);
            return;
        }

        if (!resource.AcceptsMemberWork())
            return;

        if (isAdmin)
        {
            context.Succeed(requirement);
            return;
        }

        if (context.User.GetUserId() is not { } userId) return;
        if (requirement == WorkgroupOperationRequirement.ManageMembership
                ? resource.IsCoordinator(userId)
                : resource.IsMember(userId))
            context.Succeed(requirement);
    }
}
