using Humans.Base.Extensions;
using Humans.Grants.Services;
using Microsoft.AspNetCore.Authorization;

namespace Humans.Grants.Authorization;

/// <summary>Used with a <see cref="ProgramInfo"/> as the resource.</summary>
internal sealed class ProgramOperationRequirement : IAuthorizationRequirement
{
    /// <summary>The program page: a manager of this program, Grants Admin, Admin or Board.</summary>
    public static readonly ProgramOperationRequirement View = new();

    /// <summary>Issue, revoke, resend: a manager of this program, Grants Admin or Admin. Never Board.</summary>
    public static readonly ProgramOperationRequirement Manage = new();

    /// <summary>The program itself and its managers: Grants Admin or Admin.</summary>
    public static readonly ProgramOperationRequirement Administer = new();

    private ProgramOperationRequirement()
    {
    }
}

internal sealed class ProgramAuthorizationHandler
    : AuthorizationHandler<ProgramOperationRequirement, ProgramInfo>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, ProgramOperationRequirement requirement, ProgramInfo resource)
    {
        if (GrantsRoles.AdministersGrants(context.User)
            || (requirement == ProgramOperationRequirement.View && GrantsRoles.ReadsGrants(context.User))
            || (requirement != ProgramOperationRequirement.Administer
                && context.User.GetUserId() is { } userId
                && resource.IsManager(userId)))
        {
            context.Succeed(requirement);
        }
    }
}
