using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Humans.Users.Contracts;

namespace Humans.Camps.Contracts;

public abstract class HumansCampControllerBase(
    IUserService userService,
    ICampService campService,
    IAuthorizationService authorizationService) : HumansControllerBase(userService)
{
    protected ICampService CampService => campService;

    protected Task<CampInfo?> GetCampBySlugAsync(string slug)
    {
        return campService.GetCampBySlugAsync(slug);
    }

    protected async Task<(bool IsLead, bool CanManage)> ResolveCampViewerStateAsync(CampInfo camp, Guid? userId)
    {
        // Authorize against the loaded camp, not its id: the id path re-resolves the camp
        // through the active event's projection, which cannot see a camp whose only season is
        // for a later event — locking its own lead out.
        var canManage = (await authorizationService.AuthorizeAsync(User, camp, CampOperationRequirement.Manage)).Succeeded;
        return (canManage && userId is { } viewerId && camp.IsLead(viewerId), canManage);
    }

    protected Task<(IActionResult? ErrorResult, Guid UserId, CampInfo Camp)> ResolveCampManagementAsync(string slug) =>
        ResolveCampAccessAsync(slug, CampOperationRequirement.Manage);

    /// <summary>
    /// Authorizes via <see cref="CampOperationRequirement.SubmitEvent"/>, so Workshop Leads can submit camp events
    /// without inheriting the broader Camp Lead authority.
    /// </summary>
    protected Task<(IActionResult? ErrorResult, Guid UserId, CampInfo Camp)> ResolveCampEventManagementAsync(string slug) =>
        ResolveCampAccessAsync(slug, CampOperationRequirement.SubmitEvent);

    private async Task<(IActionResult? ErrorResult, Guid UserId, CampInfo Camp)> ResolveCampAccessAsync(
        string slug, CampOperationRequirement operation)
    {
        var camp = await GetCampBySlugAsync(slug);
        if (camp is null)
        {
            return (NotFound(), default, null!);
        }

        var result = await authorizationService.AuthorizeAsync(User, camp, operation);
        if (result.Succeeded)
        {
            return (null, CurrentUserId, camp);
        }

        return (Forbid(), CurrentUserId, camp);
    }
}
