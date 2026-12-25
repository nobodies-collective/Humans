using Humans.Base.Extensions;
using Humans.Base.Authorization;
using Humans.Camps.Contracts;
using Humans.CityPlanning.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NodaTime;

namespace Humans.CityPlanning.ViewComponents;

/// <summary>
/// The placement phase box on a camp's page, contributed through <see cref="ICampPart"/>. Shown to the camp's leads
/// for the active event and to map admins; renders nothing for anyone else or when no event is active.
/// </summary>
internal sealed class CampPlacementPhaseViewComponent(
    CityPlanningService cityPlanning,
    IAuthorizationService authorization) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(Guid campId)
    {
        if (await cityPlanning.GetSettingsAsync() is not { } settings)
            return Content(string.Empty);

        if (!await CanSeeAsync(campId, settings.EventSettingsId))
            return Content(string.Empty);

        return View(new CampPlacementPhaseViewModel(
            settings.PlacementState,
            (settings.PlacementOpensOn, settings.PlacementClosesOn, settings.PlacementChangeableUntilOn)));
    }

    private async Task<bool> CanSeeAsync(Guid campId, Guid eventSettingsId)
    {
        if ((await authorization.AuthorizeAsync(UserClaimsPrincipal, PolicyNames.CityPlanningMapAdmin)).Succeeded)
            return true;

        return UserClaimsPrincipal.GetUserId() is { } userId
            && (await cityPlanning.GetLeadCampsAsync(userId, eventSettingsId)).Any(camp => camp.Id == campId);
    }
}

internal sealed record CampPlacementPhaseViewModel(
    BarrioPlacementState State,
    (LocalDate? OpensOn, LocalDate? ClosesOn, LocalDate? ChangeableUntilOn) Schedule);
