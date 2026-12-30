using Humans.Containers;
using Microsoft.Extensions.Localization;
using Humans.Camps.Contracts;
using Humans.CityPlanning.Services;
using Humans.Containers.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Controllers;
using Humans.CityPlanning.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Humans.Users.Contracts;

namespace Humans.CityPlanning.Controllers;

[Authorize]
[Route("CityPlanning")]
internal sealed class CityPlanningController(
    CityPlanningService cityPlanningService,
    IContainerService containerService,
    IStringLocalizer<ContainersResource> containersLocalizer,
    IUserService userService,
    IAuthorizationService authorizationService,
    ILogger<CityPlanningController> logger) : HumansControllerBase(userService)
{
    private async Task<bool> IsMapAdminAsync() =>
        (await authorizationService.AuthorizeAsync(User, PolicyNames.CityPlanningMapAdmin)).Succeeded;

    private async Task<IActionResult?> RequireMapAdminAsync() =>
        await IsMapAdminAsync() ? null : Forbid();

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var settings = await cityPlanningService.GetSettingsAsync();
        if (settings is null) return NotFound(); // no active event
        var isMapAdmin = await IsMapAdminAsync();
        var leadCamps = await cityPlanningService.GetLeadCampsAsync(CurrentUserId, settings.EventSettingsId);

        return View(new CityPlanningIndexViewModel
        {
            EventId = settings.EventSettingsId,
            IsMapAdmin = isMapAdmin,
            IsBarrioLead = leadCamps.Count > 0,
            PlacementState = settings.PlacementState,
            IsContainerPlacementOpen = settings.IsContainerPlacementOpen,
        });
    }

    [HttpGet("BarrioMap")]
    public async Task<IActionResult> BarrioMap()
    {
        var settings = await cityPlanningService.GetSettingsAsync();
        if (settings is null) return NotFound(); // no active event
        var isMapAdmin = await IsMapAdminAsync();
        var leadCamps = await cityPlanningService.GetLeadCampsAsync(CurrentUserId, settings.EventSettingsId);
        var userSeasonId = leadCamps.Count > 0
            ? leadCamps[0].GetSeasonForEvent(settings.EventSettingsId)?.Id
            : null;
        var seasonsWithout = await cityPlanningService.GetCampSeasonsWithoutCampPolygonAsync(settings.EventSettingsId);

        return View(new CityPlanningBarrioMapViewModel
        {
            EventId = settings.EventSettingsId,
            PlacementState = settings.PlacementState,
            IsMapAdmin = isMapAdmin,
            UserCampSeasonId = userSeasonId?.ToString() ?? string.Empty,
            SeasonsWithoutCampPolygon = [.. seasonsWithout],
            PlacementSchedule = (settings.PlacementOpensOn, settings.PlacementClosesOn, settings.PlacementChangeableUntilOn),
        });
    }

    [HttpGet("BarrioMap/Admin")]
    public async Task<IActionResult> Admin()
    {
        var error = await RequireMapAdminAsync();
        if (error is not null) return error;

        var settings = await cityPlanningService.GetSettingsAsync();
        if (settings is null) return NotFound(); // no active event
        ViewBag.Settings = settings;
        return View();
    }

    [HttpPost("BarrioMap/Admin/OpenContainerPlacement")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> OpenContainerPlacement()
    {
        var error = await RequireMapAdminAsync();
        if (error is not null) return error;

        var settings = await cityPlanningService.GetSettingsAsync();
        if (settings is null) return NotFound(); // no active event
        await cityPlanningService.OpenContainerPlacementAsync();
        SetSuccess("Container placement phase opened.");
        return RedirectToAction(nameof(Containers), new { eventId = settings.EventSettingsId });
    }

    [HttpPost("BarrioMap/Admin/CloseContainerPlacement")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CloseContainerPlacement()
    {
        var error = await RequireMapAdminAsync();
        if (error is not null) return error;

        var settings = await cityPlanningService.GetSettingsAsync();
        if (settings is null) return NotFound(); // no active event
        await cityPlanningService.CloseContainerPlacementAsync();
        SetSuccess("Container placement phase closed.");
        return RedirectToAction(nameof(Containers), new { eventId = settings.EventSettingsId });
    }

    [HttpPost("BarrioMap/Admin/UploadLimitZone")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(11 * 1024 * 1024)] // 10 MB GeoJSON plus multipart overhead; service enforces the file cap.
    public Task<IActionResult> UploadLimitZone(IFormFile? file) =>
        UploadGeoJsonAsync(file, "Limit zone", f => cityPlanningService.UpdateLimitZoneFromUploadAsync(f));

    [HttpPost("BarrioMap/Admin/UploadOfficialZones")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(11 * 1024 * 1024)] // 10 MB GeoJSON plus multipart overhead; service enforces the file cap.
    public Task<IActionResult> UploadOfficialZones(IFormFile? file) =>
        UploadGeoJsonAsync(file, "Official zones", f => cityPlanningService.UpdateOfficialZonesFromUploadAsync(f));

    [HttpGet("BarrioMap/Admin/DownloadLimitZone")]
    public Task<IActionResult> DownloadLimitZone() =>
        DownloadGeoJsonAsync(s => s.LimitZoneGeoJson, "limit-zone");

    [HttpGet("BarrioMap/Admin/DownloadOfficialZones")]
    public Task<IActionResult> DownloadOfficialZones() =>
        DownloadGeoJsonAsync(s => s.OfficialZonesGeoJson, "official-zones");

    [HttpPost("BarrioMap/Admin/DeleteLimitZone")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> DeleteLimitZone() =>
        DeleteAdminResourceAsync("Limit zone", () => cityPlanningService.DeleteLimitZoneAsync());

    [HttpPost("BarrioMap/Admin/DeleteOfficialZones")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> DeleteOfficialZones() =>
        DeleteAdminResourceAsync("Official zones", () => cityPlanningService.DeleteOfficialZonesAsync());

    [HttpPost("BarrioMap/Admin/UpdatePlacementSchedule")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.CityPlanningMapAdmin)]
    public async Task<IActionResult> UpdatePlacementSchedule(
        int? opensOffset, int? closesOffset, int? changeableUntilOffset, bool? placementOverride)
    {
        var error = await RequireMapAdminAsync();
        if (error is not null) return error;

        // A non-numeric field binds as null; refuse it rather than silently clearing that day.
        if (!ModelState.IsValid)
        {
            SetError("Schedule days must be whole numbers.");
            return Redirect("/Settings#city-planning");
        }

        var result = await cityPlanningService.UpdatePlacementScheduleAsync(
            opensOffset, closesOffset, changeableUntilOffset, placementOverride);
        if (!result.Success)
        {
            SetError(PlacementScheduleErrorMessage(result.ErrorKey));
            return Redirect("/Settings#city-planning");
        }

        SetSuccess("Barrio placement saved.");
        return Redirect("/Settings#city-planning");
    }

    private static string PlacementScheduleErrorMessage(string? errorKey) => errorKey switch
    {
        "OutOfRange" => $"Schedule days must be within {CityPlanningService.MaxPlacementOffsetDays} days of gate opening.",
        "ClosesBeforeOpens" => "The closing day must not come before the opening day.",
        "ChangeableWithoutClose" => "Set a closing day before a changeable-until day.",
        "ChangeableBeforeCloses" => "The changeable-until day must not come before the closing day.",
        _ => "Invalid placement schedule.",
    };

    /// <summary>File read, size limit and JSON validation belong to the service's *FromUploadAsync method.</summary>
    private async Task<IActionResult> UploadGeoJsonAsync(
        IFormFile? file,
        string namePretty,
        Func<IFormFile?, Task<CityPlanningUpdateResult>> updateFromUploadAsync)
    {
        var error = await RequireMapAdminAsync();
        if (error is not null) return error;

        var result = await updateFromUploadAsync(file);
        if (!result.Success)
        {
            SetError(UploadErrorMessage(result.ErrorKey));
            return RedirectToAction(nameof(Admin));
        }

        SetSuccess($"{namePretty} uploaded.");
        return RedirectToAction(nameof(Admin));
    }

    private static string UploadErrorMessage(string? errorKey) => errorKey switch
    {
        "MissingFile" => "Please select a GeoJSON file to upload.",
        "FileTooLarge" => "File too large. Maximum size is 10 MB.",
        _ => "Invalid GeoJSON file. Please upload a valid JSON file.",
    };

    private async Task<IActionResult> DownloadGeoJsonAsync(
        Func<CityPlanningSettingsDto, string?> selector,
        string filenamePrefix)
    {
        var error = await RequireMapAdminAsync();
        if (error is not null) return error;

        var settings = await cityPlanningService.GetSettingsAsync();
        if (settings is null) return NotFound(); // no active event
        var content = selector(settings);
        if (content is null) return NotFound();

        var bytes = System.Text.Encoding.UTF8.GetBytes(content);
        return File(bytes, "application/geo+json", $"{filenamePrefix}-{settings.EventName}.geojson");
    }

    private async Task<IActionResult> DeleteAdminResourceAsync(
        string namePretty,
        Func<Task> deleteAsync)
    {
        var error = await RequireMapAdminAsync();
        if (error is not null) return error;

        await deleteAsync();
        SetSuccess($"{namePretty} deleted.");
        return RedirectToAction(nameof(Admin));
    }

    [HttpGet("ContainerMap/{eventId:guid}")]
    public async Task<IActionResult> ContainerMap(Guid eventId)
    {
        // Map pages require a current event, including when viewing a different event.
        if (await cityPlanningService.GetSettingsAsync() is null) return NotFound(); // no active event
        if (await cityPlanningService.GetSettingsAsync(eventId) is not { } settings) return NotFound();

        var isMapAdmin = await IsMapAdminAsync();
        var userCamp = (await cityPlanningService.GetLeadCampsAsync(CurrentUserId, eventId)).FirstOrDefault();

        // A lead may open the map for their camp under the same Place rule the placement writes enforce.
        if (!isMapAdmin &&
            (userCamp is null || !(await authorizationService.AuthorizeAsync(
                User, new ContainerAuthorizationTarget(userCamp.Id) { EventSettingsId = eventId }, ContainerOperationRequirement.Place)).Succeeded))
        {
            return Forbid();
        }

        var (campSlug, campName) = LeadCampDisplay(isMapAdmin, userCamp, eventId);

        return View(new ContainerMapViewModel
        {
            EventId = eventId,
            EventName = settings.EventName,
            IsMapAdmin = isMapAdmin,
            UserCampId = userCamp?.Id.ToString() ?? string.Empty,
            CampSlug = campSlug,
            CampName = campName,
        });
    }

    [HttpGet("BarrioMap/Admin/Containers/{eventId:guid}/Print")]
    public async Task<IActionResult> PrintContainerPlacements(Guid eventId)
    {
        var error = await RequireMapAdminAsync();
        if (error is not null) return error;

        if (await cityPlanningService.GetSettingsAsync(eventId) is not { } settings) return NotFound();
        var placements = (await containerService.GetPlacementsForEventAsync(eventId))
            .Where(placement => placement.IsPlaced)
            .ToDictionary(placement => placement.ContainerId);
        var containers = (await containerService.GetAllAsync())
            .Where(container => placements.ContainsKey(container.Id))
            .OrderBy(container => container.RegistrationNumber, StringComparer.OrdinalIgnoreCase)
            .ThenBy(container => container.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(container => container.Id)
            .Select(container => new ContainerWithPlacement(container, placements[container.Id]))
            .ToList();
        var camps = await cityPlanningService.GetCampPolygonsAsync(eventId);

        return View(new ContainerPlacementSheetsViewModel(eventId, settings.EventName, containers, camps,
            settings.LimitZoneGeoJson, settings.OfficialZonesGeoJson));
    }

    private static (string Slug, string Name) LeadCampDisplay(bool isMapAdmin, CampInfo? userCamp, Guid eventId)
    {
        if (isMapAdmin || userCamp is null) return (string.Empty, string.Empty);
        var season = userCamp.Seasons.First(s => s.EventSettingsId == eventId);
        return (userCamp.Slug, season.Name);
    }

    [HttpGet("BarrioMap/Admin/Containers/{eventId:guid}")]
    public Task<IActionResult> Containers(Guid eventId) => ContainersPageAsync(eventId);

    private async Task<IActionResult> ContainersPageAsync(
        Guid eventId, Guid? refusedKey = null, ContainerFormModel? refused = null)
    {
        var error = await RequireMapAdminAsync();
        if (error is not null) return error;

        if (await cityPlanningService.GetSettingsAsync(eventId) is not { } settings) return NotFound();
        var overview = await containerService.GetAdminOverviewAsync(eventId);

        var vm = new OrgContainerIndexViewModel
        {
            EventId = eventId,
            EventName = settings.EventName,
            IsContainerPlacementOpen = settings.IsContainerPlacementOpen,
            IsActiveEvent = (await cityPlanningService.GetSettingsAsync())?.EventSettingsId == eventId,
            BarrioGroups = [.. overview
                .OrderBy(g => g.CampName, StringComparer.OrdinalIgnoreCase)
                .Select(g => g with
                {
                    Containers = [.. g.Containers.OrderBy(c => c.Container.Name, StringComparer.OrdinalIgnoreCase)],
                })],
            RefusedKey = refusedKey,
            Refused = refused,
        };

        return View(nameof(Containers), vm);
    }

    [HttpPost("BarrioMap/Admin/Containers/{eventId:guid}/Barrios/{campId}/Create")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(55 * 1024 * 1024)] // 5 images × 10 MB plus multipart overhead; service enforces the per-image cap
    public async Task<IActionResult> CreateBarrioContainer(Guid eventId, Guid campId, ContainerFormModel model)
    {
        if (!ModelState.IsValid) return await ContainersPageAsync(eventId, campId, model);

        var result = await containerService.CreateAsync(model.ToContainerData(campId));
        if (result.ErrorKey is { } key)
        {
            logger.LogWarning("Container create refused for camp {CampId}, event {EventId}: {ErrorKey}", campId, eventId, key);
            ModelState.AddModelError(result.ErrorField ?? nameof(model.Name), containersLocalizer[key, result.ErrorArgs ?? []].Value);
            return await ContainersPageAsync(eventId, campId, model);
        }

        SetSuccess("Container added.");
        return RedirectToAction(nameof(Containers), new { eventId });
    }

    [HttpPost("BarrioMap/Admin/Containers/{eventId:guid}/{id}/Edit")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(55 * 1024 * 1024)] // 5 images × 10 MB plus multipart overhead; service enforces the per-image cap
    public async Task<IActionResult> EditContainer(Guid eventId, Guid id, ContainerFormModel model)
    {
        var container = await containerService.GetByIdAsync(id);
        if (container is null) return NotFound();

        if (!ModelState.IsValid) return await ContainersPageAsync(eventId, id, model);

        var result = await containerService.UpdateAsync(id, model.ToContainerData(container.CampId));
        if (result.ErrorKey is { } key)
        {
            logger.LogWarning("Container update refused for camp {CampId}, event {EventId}: {ErrorKey}", container.CampId, eventId, key);
            ModelState.AddModelError(result.ErrorField ?? nameof(model.Name), containersLocalizer[key, result.ErrorArgs ?? []].Value);
            return await ContainersPageAsync(eventId, id, model);
        }

        SetSuccess("Container updated.");
        return RedirectToAction(nameof(Containers), new { eventId });
    }

    [HttpPost("BarrioMap/Admin/Containers/{eventId:guid}/{id}/Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteContainer(Guid eventId, Guid id)
    {
        var container = await containerService.GetByIdAsync(id);
        if (container is null) return NotFound();

        await containerService.DeleteAsync(id);
        SetSuccess("Container deleted.");
        return RedirectToAction(nameof(Containers), new { eventId });
    }
}
