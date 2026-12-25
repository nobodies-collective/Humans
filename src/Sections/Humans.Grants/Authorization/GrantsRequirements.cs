using Humans.Base.Extensions;
using Humans.Base.Authorization;
using Humans.Base.Constants;
using Humans.Grants.Services;
using Microsoft.AspNetCore.Authorization;

namespace Humans.Grants.Authorization;

internal sealed class ManagesGrantsRequirement : IAuthorizationRequirement, IDescribedRequirement
{
    public IReadOnlyList<string> Admits => [RoleNames.Admin, GrantsRoles.GrantsAdmin, RoleNames.Board, "Grant program managers"];
}

/// <summary>The role short-circuit avoids a query on the common admin path.</summary>
internal sealed class GrantsPolicyHandler(IGrantManagement grants) : AuthorizationHandler<ManagesGrantsRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ManagesGrantsRequirement requirement)
    {
        if (GrantsRoles.ReadsGrants(context.User)
            || (context.User.GetUserId() is { } userId && await grants.ManagesAnyProgramAsync(userId)))
        {
            context.Succeed(requirement);
        }
    }
}
