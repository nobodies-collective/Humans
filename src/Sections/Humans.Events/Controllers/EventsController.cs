using Humans.Events.Services.Dtos;
using Humans.Events.Services;
using Humans.Camps.Contracts;
using Humans.Settings.Contracts;
using Humans.Events.Domain;
using Humans.Events.Filters;
using Humans.Events.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NodaTime;
using static Humans.Events.Helpers.EventsLookupHelpers;
using static Humans.Events.Helpers.EventsTimeHelpers;
using Humans.Events.Contracts;
using Humans.Users.Contracts;

namespace Humans.Events.Controllers;

[Authorize]
[Route("Events")]
[ServiceFilter(typeof(EventsFeatureFilter))]
internal sealed class EventsController(
    IEventManagement guide,
    ISettingsService settingsService,
    IUserService users,
    ICampService camps,
    IAuthorizationService authorizationService,
    IClock clock,
    ILogger<EventsController> logger,
    IStringLocalizer<EventsResource> localizer) : HumansCampControllerBase(users, camps, authorizationService)
{
    private readonly EventGuidePageBuilder _guidePageBuilder = new(guide, settingsService, camps);

    [HttpGet("MySubmissions")]
    public async Task<IActionResult> MySubmissions()
    {
        var guideSettings = await guide.GetGuideSettingsAsync();
        var eventSettings = await LoadBurnSettingsAsync(settingsService, guideSettings);
        var isSubmissionOpen = IsSubmissionOpen(guideSettings);
        // Forced closed: the dates would promise an opening that is not coming.
        var datesDecide = guideSettings is { SubmissionWindow.Override: null };

        var tz = eventSettings?.TimeZone;

        var personalSummary = await guide.GetUserSubmissionsSummaryAsync(CurrentUserId);

        // Camps the user leads or runs workshops for.
        var barrioBlocks = new List<BarrioSubmissionsBlock>();
        var managedCamps = (await LoadCampsByIdAsync(CampService, guideSettings?.EventSettingsId)).Values;
        foreach (var camp in managedCamps)
        {
            if (guideSettings is null || !camp.IsEventManager(CurrentUserId, guideSettings.EventSettingsId))
                continue;

            var summary = await guide.GetCampSubmissionsSummaryAsync(camp.Id, guideSettings.EventSettingsId);
            var campName = ResolveCampDisplayName(camp, guideSettings.EventSettingsId);
            barrioBlocks.Add(new BarrioSubmissionsBlock
            {
                CampName = campName,
                CampSlug = camp.Slug,
                SubmittedCount = summary.SubmittedCount,
                ApprovedCount = summary.ApprovedCount,
                PendingCount = summary.PendingCount,
                Events = [.. summary.Events.OrderByDescending(e => e.SubmittedAt).Select(e => new SubmissionEventRowViewModel
                {
                    Id = e.Id,
                    Title = e.Title,
                    CategoryName = e.CategoryName,
                    StartAt = ToLocalDateTime(e.StartAt, tz),
                    Status = e.Status,
                    PriorityRank = e.PriorityRank,
                    CanEdit = e.CanEdit,
                    CanWithdraw = e.CanWithdraw,
                })],
            });
        }

        foreach (var block in barrioBlocks)
        {
            var key = $"BulkErrors_{block.CampSlug}";
            if (TempData[key] is string json)
                block.BulkUploadErrors = System.Text.Json.JsonSerializer.Deserialize<List<BulkImportRowError>>(json) ?? [];
        }

        var model = new MySubmissionsViewModel
        {
            IsSubmissionOpen = isSubmissionOpen,
            SubmissionOpenAt = datesDecide ? ToLocalDateTime(guideSettings!.SubmissionWindow.OpensAt!.Value, tz) : null,
            SubmissionCloseAt = datesDecide ? ToLocalDateTime(guideSettings!.SubmissionWindow.ClosesAt!.Value, tz) : null,
            TimeZoneId = eventSettings?.TimeZoneId,
            Personal = new PersonalSubmissionsBlock
            {
                SubmittedCount = personalSummary.SubmittedCount,
                ApprovedCount = personalSummary.ApprovedCount,
                PendingCount = personalSummary.PendingCount,
                Events = [.. personalSummary.Events.OrderByDescending(e => e.SubmittedAt).Select(e => new SubmissionEventRowViewModel
                {
                    Id = e.Id,
                    Title = e.Title,
                    CategoryName = e.CategoryName,
                    StartAt = ToLocalDateTime(e.StartAt, tz),
                    Status = e.Status,
                    CanEdit = e.CanEdit,
                    CanWithdraw = e.CanWithdraw,
                })],
            },
            Barrios = barrioBlocks,
        };

        return View(model);
    }

    [HttpGet("Submit")]
    public async Task<IActionResult> Submit()
    {
        var guideSettings = await guide.GetGuideSettingsAsync();
        if (!IsSubmissionOpen(guideSettings))
        {
            SetError(localizer["Events_SubmissionWindowClosed"].Value);
            return RedirectToAction(nameof(MySubmissions));
        }

        var eventSettings = await LoadBurnSettingsAsync(settingsService, guideSettings)
            ?? throw new InvalidOperationException("Event settings not configured.");
        var model = await BuildFormAsync(eventSettings);
        return View("IndividualEventForm", model);
    }

    [HttpPost("Submit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(IndividualEventFormViewModel model)
    {
        var guideSettings = await guide.GetGuideSettingsAsync();
        if (!IsSubmissionOpen(guideSettings))
        {
            SetError(localizer["Events_SubmissionWindowClosed"].Value);
            return RedirectToAction(nameof(MySubmissions));
        }

        var eventSettings = await LoadBurnSettingsAsync(settingsService, guideSettings)
            ?? throw new InvalidOperationException("Event settings not configured.");

        ValidateRecurrenceDays(model.IsRecurring, model.RecurrenceDays, eventSettings);
        ValidateSchedule(model.StartDate,
            model.IsAllDay ? LocalTime.Midnight : model.StartTime,
            model.IsAllDay ? Event.AllDayDurationMinutes : model.DurationMinutes, eventSettings);

        if (!ModelState.IsValid)
        {
            await PopulateDropdownsAsync(model, eventSettings);
            return View("IndividualEventForm", model);
        }

        var tz = eventSettings.TimeZone;
        var (startTime, durationMinutes) = Event.ResolveAllDaySchedule(
            model.IsAllDay, model.StartTime, model.DurationMinutes);

        var guideEvent = new Event
        {
            Id = Guid.NewGuid(),
            CampId = null,
            GuideSharedVenueId = model.VenueId,
            SubmitterUserId = CurrentUserId,
            CategoryId = model.CategoryId,
            Title = model.Title,
            Description = model.Description,
            LocationNote = model.LocationNote,
            Host = model.Host,
            StartAt = ToInstant(model.StartDate + startTime, tz),
            DurationMinutes = durationMinutes,
            IsRecurring = model.IsRecurring,
            RecurrenceDays = model.IsRecurring ? model.RecurrenceDays : null,
        };

        // The service validates the window, recurrence and selections before the Submit transition.
        var viewUrl = Url.Action(nameof(MySubmissions), "Events", null, Request.Scheme);
        var result = await guide.SubmitEventAsync(guideEvent, viewUrl);
        if (result.ErrorKey is { } errorKey)
        {
            logger.LogWarning("Event submission refused for category {CategoryId}: {ErrorKey}", model.CategoryId, errorKey);
            if (string.Equals(errorKey, "Events_SubmissionWindowClosed", StringComparison.Ordinal))
            {
                SetError(localizer[errorKey].Value);
                return RedirectToAction(nameof(MySubmissions));
            }
            ModelState.AddModelError(result.Field ?? string.Empty, localizer[errorKey].Value);
            await PopulateDropdownsAsync(model, eventSettings);
            return View("IndividualEventForm", model);
        }

        logger.LogInformation("User {UserId} submitted individual event '{Title}'", CurrentUserId, model.Title);

        SetSuccess(FormatEventFeedback("Events_SubmittedForReview", model.Title));
        return RedirectToAction(nameof(MySubmissions));
    }

    [HttpGet("Submit/{eventId:guid}/Edit")]
    public async Task<IActionResult> Edit(Guid eventId)
    {
        var editable = await RequireEditableIndividualEventAsync(eventId, CurrentUserId);
        if (editable.Error is not null) return editable.Error;
        var guideEvent = editable.Event!;

        var guideSettings = await guide.GetGuideSettingsAsync();
        if (guideSettings == null)
        {
            SetError(localizer["Events_GuideSettingsUnavailable"].Value);
            return RedirectToAction(nameof(MySubmissions));
        }

        var eventSettings = await LoadBurnSettingsAsync(settingsService, guideSettings, eventSettingsId: guideEvent.EventSettingsId)
            ?? throw new InvalidOperationException("Event settings not configured.");
        var tz = eventSettings.TimeZone;
        var localStart = ToLocalDateTime(guideEvent.StartAt, tz);

        var model = await BuildFormAsync(eventSettings);
        PopulateProposalForm(model, guideEvent, localStart);
        model.VenueId = guideEvent.GuideSharedVenueId ?? Guid.Empty;
        model.IsAllDay = guideEvent.IsAllDay;
        model.DurationMinutes = guideEvent.DurationMinutes;

        return View("IndividualEventForm", model);
    }

    [HttpPost("Submit/{eventId:guid}/Edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(Guid eventId, IndividualEventFormViewModel model)
    {
        var editable = await RequireEditableIndividualEventAsync(eventId, CurrentUserId);
        if (editable.Error is not null) return editable.Error;

        var guideSettings = await guide.GetGuideSettingsAsync();
        if (guideSettings == null)
        {
            SetError(localizer["Events_GuideSettingsUnavailable"].Value);
            return RedirectToAction(nameof(MySubmissions));
        }

        var eventSettings = await LoadBurnSettingsAsync(settingsService, guideSettings, eventSettingsId: editable.Event!.EventSettingsId)
            ?? throw new InvalidOperationException("Event settings not configured.");

        ValidateRecurrenceDays(model.IsRecurring, model.RecurrenceDays, eventSettings);
        ValidateSchedule(model.StartDate,
            model.IsAllDay ? LocalTime.Midnight : model.StartTime,
            model.IsAllDay ? Event.AllDayDurationMinutes : model.DurationMinutes, eventSettings);

        if (!ModelState.IsValid)
        {
            model.Id = eventId;
            await PopulateDropdownsAsync(model, eventSettings);
            return View("IndividualEventForm", model);
        }

        var tz = eventSettings.TimeZone;
        var (startTime, durationMinutes) = Event.ResolveAllDaySchedule(
            model.IsAllDay, model.StartTime, model.DurationMinutes);

        var result = await guide.ResubmitAsync(eventId, new EventEdit(
            model.CategoryId, model.VenueId, model.Title, model.Description,
            ToInstant(model.StartDate + startTime, tz), durationMinutes,
            model.LocationNote, model.Host, model.IsRecurring, model.RecurrenceDays, PriorityRank: null));
        if (result.ErrorKey is { } errorKey)
        {
            logger.LogWarning("Event resubmission refused for event {EventId}, category {CategoryId}: {ErrorKey}", eventId, model.CategoryId, errorKey);
            ModelState.AddModelError(result.Field ?? string.Empty, localizer[errorKey].Value);
            model.Id = eventId;
            await PopulateDropdownsAsync(model, eventSettings);
            return View("IndividualEventForm", model);
        }

        logger.LogInformation("User {UserId} updated event '{Title}' ({EventId})", CurrentUserId, model.Title, eventId);

        SetSuccess(FormatEventFeedback("Events_ResubmittedForReview", model.Title));
        return RedirectToAction(nameof(MySubmissions));
    }

    [HttpPost("Submit/{eventId:guid}/Withdraw")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Withdraw(Guid eventId)
    {
        var guideEvent = await guide.GetUserEventAsync(eventId, CurrentUserId);
        if (guideEvent == null) return NotFound();

        if (!guideEvent.CanWithdraw)
        {
            SetError(localizer["Events_NotWithdrawable"].Value);
            return RedirectToAction(nameof(MySubmissions));
        }

        await guide.WithdrawEventAsync(guideEvent.Id);

        logger.LogInformation("User {UserId} withdrew event '{Title}' ({EventId})", CurrentUserId, guideEvent.Title, eventId);
        SetSuccess(FormatEventFeedback("Events_Withdrawn", guideEvent.Title));
        return RedirectToAction(nameof(MySubmissions));
    }

    [HttpGet("Schedule")]
    public async Task<IActionResult> Schedule()
    {
        var model = await _guidePageBuilder.BuildScheduleAsync(CurrentUserId);

        return View(model);
    }

    [HttpGet("Browse")]
    public async Task<IActionResult> Browse(
        [FromQuery(Name = "days")] int[]? days, Guid? categoryId, Guid? venueId, string? q, bool favouritesOnly = false)
    {
        var model = await _guidePageBuilder.BuildBrowseAsync(CurrentUserId, days, categoryId, venueId, q, favouritesOnly);

        return View(model);
    }

    private async Task<(IActionResult? Error, EventInfo? Event)> RequireEditableIndividualEventAsync(
        Guid eventId, Guid userId)
    {
        var guideEvent = await guide.GetEventForModerationAsync(eventId);
        if (guideEvent is null || guideEvent.CampId != null) return (NotFound(), null);
        if (guideEvent.SubmitterUserId != userId && !EventsRoles.IsEventsAdmin(User))
            return (Forbid(), null);
        if (!guideEvent.CanEdit)
        {
            SetError(localizer["Events_NotEditable"].Value);
            return (RedirectToAction(nameof(MySubmissions)), null);
        }
        return (null, guideEvent);
    }

    private bool IsSubmissionOpen(EventGuideSettingsView? settings) =>
        settings?.SubmissionWindow.IsOpenAt(clock.GetCurrentInstant()) ?? false;

    private void ValidateSchedule(LocalDate date, LocalTime time, int durationMinutes, EventSettingsInfo settings)
    {
        if (!ModelState.IsValid || CanDisplaySchedule(
            date + time, durationMinutes, settings.TimeZone)) return;
        logger.LogWarning("Event form rejected: schedule is outside the supported calendar range");
        ModelState.AddModelError(nameof(IndividualEventFormViewModel.StartDate),
            localizer["Events_Upload_DateRange"].Value);
    }

    private void ValidateRecurrenceDays(bool isRecurring, string? days, EventSettingsInfo settings)
    {
        if (!isRecurring || EventRecurrenceDays.OffsetProblem(days, settings.EventEndOffset) is not { } problem) return;
        logger.LogWarning("Event form rejected: recurrence {Problem}", problem);
        ModelState.AddModelError(nameof(IndividualEventFormViewModel.RecurrenceDays),
            localizer["Events_RecurrenceDaysInvalid"].Value);
    }

    private static void PopulateProposalForm(EventProposalFormViewModel model, EventInfo guideEvent, LocalDateTime localStart)
    {
        model.Id = guideEvent.Id;
        model.Title = guideEvent.Title;
        model.Description = guideEvent.Description;
        model.CategoryId = guideEvent.CategoryId;
        model.StartDate = localStart.Date;
        model.StartTime = localStart.TimeOfDay;
        model.LocationNote = guideEvent.LocationNote;
        model.Host = guideEvent.Host;
        model.IsRecurring = guideEvent.IsRecurring;
        model.RecurrenceDays = guideEvent.RecurrenceDays;
        model.IsResubmit = guideEvent.IsResubmission;
    }

    private async Task<IndividualEventFormViewModel> BuildFormAsync(EventSettingsInfo burn)
    {
        var model = new IndividualEventFormViewModel
        {
            TimeZoneId = burn.TimeZoneId,
        };
        await PopulateDropdownsAsync(model, burn);
        return model;
    }

    private async Task PopulateDropdownsAsync(EventProposalFormViewModel model, EventSettingsInfo burn)
    {
        var categories = await guide.GetActiveCategoriesAsync();
        var venues = model is IndividualEventFormViewModel
            ? await guide.GetActiveVenuesAsync()
            : [];

        model.Categories = [.. categories.OrderBy(c => c.DisplayOrder)];
        if (model is IndividualEventFormViewModel individual)
            individual.Venues = [.. venues.OrderBy(v => v.DisplayOrder)];
        model.TimeZoneId = burn.TimeZoneId;

        model.EventDays = BuildEventDayOptions(burn);
    }

    private async Task<(IActionResult? Error, CampInfo Camp, EventInfo? Submission)> ResolveCampEventAsync(
        string slug, Guid? eventSettingsId, Guid? submissionId = null)
    {
        var camp = await GetCampBySlugAsync(slug);
        if (camp is null)
            return (NotFound(), null!, null);

        EventInfo? submission = null;
        if (submissionId is { } id)
        {
            submission = await guide.GetCampEventAsync(id, camp.Id);
            if (submission is null)
                return (NotFound(), camp, null);
            eventSettingsId = submission.EventSettingsId;
        }

        var access = await AuthorizeCampEventAsync(camp, eventSettingsId);
        return (access.Succeeded ? null : Forbid(), camp, submission);
    }

    [HttpGet("Barrio/{slug}/Submit")]
    public async Task<IActionResult> BarrioSubmit(string slug)
    {
        var guideSettings = await guide.GetGuideSettingsAsync();
        var (error, camp, _) = await ResolveCampEventAsync(slug, guideSettings?.EventSettingsId);
        if (error is not null) return error;

        if (!IsSubmissionOpen(guideSettings))
        {
            SetError(localizer["Events_SubmissionWindowClosed"].Value);
            return RedirectToAction(nameof(MySubmissions));
        }

        var eventSettings = await LoadBurnSettingsAsync(settingsService, guideSettings)
            ?? throw new InvalidOperationException("Event settings not configured.");
        var model = await BuildBarrioFormAsync(slug, camp, eventSettings);
        return View("BarrioEventForm", model);
    }

    [HttpPost("Barrio/{slug}/Submit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BarrioCreate(string slug, CampEventFormViewModel model)
    {
        var guideSettings = await guide.GetGuideSettingsAsync();
        var (error, camp, _) = await ResolveCampEventAsync(slug, guideSettings?.EventSettingsId);
        if (error is not null) return error;

        if (!IsSubmissionOpen(guideSettings))
        {
            SetError(localizer["Events_SubmissionWindowClosed"].Value);
            return RedirectToAction(nameof(MySubmissions));
        }

        var eventSettings = await LoadBurnSettingsAsync(settingsService, guideSettings)
            ?? throw new InvalidOperationException("Event settings not configured.");

        ValidateRecurrenceDays(model.IsRecurring, model.RecurrenceDays, eventSettings);
        ValidateSchedule(model.StartDate, model.StartTime, model.DurationMinutes, eventSettings);

        if (!ModelState.IsValid)
        {
            model.CampName = ResolveCampDisplayName(camp, eventSettings.Id);
            model.CampSlug = slug;
            await PopulateDropdownsAsync(model, eventSettings);
            return View("BarrioEventForm", model);
        }

        var tz = eventSettings.TimeZone;
        var guideEvent = new Event
        {
            Id = Guid.NewGuid(),
            CampId = camp.Id,
            SubmitterUserId = CurrentUserId,
            EventSettingsId = eventSettings.Id,
            CategoryId = model.CategoryId,
            Title = model.Title,
            Description = model.Description,
            LocationNote = model.LocationNote,
            Host = model.Host,
            StartAt = ToInstant(model.StartDate + model.StartTime, tz),
            DurationMinutes = model.DurationMinutes,
            IsRecurring = model.IsRecurring,
            RecurrenceDays = model.IsRecurring ? model.RecurrenceDays : null,
            PriorityRank = model.PriorityRank,
        };

        // The service validates the window, recurrence and selections before the Submit transition.
        var viewUrl = Url.Action(nameof(MySubmissions), "Events", null, Request.Scheme);
        var result = await guide.SubmitEventAsync(guideEvent, viewUrl);
        if (result.ErrorKey is { } errorKey)
        {
            logger.LogWarning("Event submission refused for category {CategoryId}: {ErrorKey}", model.CategoryId, errorKey);
            if (string.Equals(errorKey, "Events_SubmissionWindowClosed", StringComparison.Ordinal))
            {
                SetError(localizer[errorKey].Value);
                return RedirectToAction(nameof(MySubmissions));
            }
            ModelState.AddModelError(result.Field ?? string.Empty, localizer[errorKey].Value);
            model.CampName = ResolveCampDisplayName(camp, eventSettings.Id);
            model.CampSlug = slug;
            await PopulateDropdownsAsync(model, eventSettings);
            return View("BarrioEventForm", model);
        }
        logger.LogInformation("User {UserId} submitted barrio event '{Title}' for camp {CampId}", CurrentUserId, model.Title, camp.Id);

        SetSuccess(FormatEventFeedback("Events_SubmittedForReview", model.Title));
        return RedirectToAction(nameof(MySubmissions));
    }

    [HttpGet("Barrio/{slug}/{eventId:guid}/Edit")]
    public async Task<IActionResult> BarrioEdit(string slug, Guid eventId)
    {
        var (error, camp, submission) = await ResolveCampEventAsync(slug, null, eventId);
        if (error is not null) return error;
        var guideEvent = submission!;

        if (!guideEvent.CanEdit)
        {
            SetError(localizer["Events_NotEditable"].Value);
            return RedirectToAction(nameof(MySubmissions));
        }

        var guideSettings = await guide.GetGuideSettingsAsync()
            ?? throw new InvalidOperationException("Guide settings not configured.");
        var eventSettings = await LoadBurnSettingsAsync(settingsService, guideSettings, eventSettingsId: guideEvent.EventSettingsId)
            ?? throw new InvalidOperationException("Event settings not configured.");
        var tz = eventSettings.TimeZone;
        var localStart = ToLocalDateTime(guideEvent.StartAt, tz);

        var model = await BuildBarrioFormAsync(slug, camp, eventSettings);
        PopulateProposalForm(model, guideEvent, localStart);
        model.DurationMinutes = guideEvent.DurationMinutes;
        model.PriorityRank = guideEvent.PriorityRank;

        return View("BarrioEventForm", model);
    }

    [HttpPost("Barrio/{slug}/{eventId:guid}/Edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BarrioUpdate(string slug, Guid eventId, CampEventFormViewModel model)
    {
        var (error, camp, submission) = await ResolveCampEventAsync(slug, null, eventId);
        if (error is not null) return error;
        var guideEvent = submission!;

        if (!guideEvent.CanEdit)
        {
            SetError(localizer["Events_NotEditable"].Value);
            return RedirectToAction(nameof(MySubmissions));
        }

        var guideSettings = await guide.GetGuideSettingsAsync()
            ?? throw new InvalidOperationException("Guide settings not configured.");
        var eventSettings = await LoadBurnSettingsAsync(settingsService, guideSettings, eventSettingsId: guideEvent.EventSettingsId)
            ?? throw new InvalidOperationException("Event settings not configured.");

        ValidateRecurrenceDays(model.IsRecurring, model.RecurrenceDays, eventSettings);
        ValidateSchedule(model.StartDate, model.StartTime, model.DurationMinutes, eventSettings);

        if (!ModelState.IsValid)
        {
            model.Id = eventId;
            model.CampName = ResolveCampDisplayName(camp, eventSettings.Id);
            model.CampSlug = slug;
            await PopulateDropdownsAsync(model, eventSettings);
            return View("BarrioEventForm", model);
        }

        var tz = eventSettings.TimeZone;
        var result = await guide.ResubmitAsync(eventId, new EventEdit(
            model.CategoryId, VenueId: null, model.Title, model.Description,
            ToInstant(model.StartDate + model.StartTime, tz), model.DurationMinutes,
            model.LocationNote, model.Host, model.IsRecurring, model.RecurrenceDays, model.PriorityRank));
        if (result.ErrorKey is { } errorKey)
        {
            logger.LogWarning("Event resubmission refused for event {EventId}, category {CategoryId}: {ErrorKey}", eventId, model.CategoryId, errorKey);
            ModelState.AddModelError(result.Field ?? string.Empty, localizer[errorKey].Value);
            model.Id = eventId;
            model.CampName = ResolveCampDisplayName(camp, eventSettings.Id);
            model.CampSlug = slug;
            await PopulateDropdownsAsync(model, eventSettings);
            return View("BarrioEventForm", model);
        }

        logger.LogInformation("User {UserId} updated barrio event '{Title}' ({EventId})", CurrentUserId, model.Title, eventId);

        SetSuccess(FormatEventFeedback("Events_ResubmittedForReview", model.Title));
        return RedirectToAction(nameof(MySubmissions));
    }

    [HttpPost("Barrio/{slug}/{eventId:guid}/Withdraw")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BarrioWithdraw(string slug, Guid eventId)
    {
        var (error, _, submission) = await ResolveCampEventAsync(slug, null, eventId);
        if (error is not null) return error;
        var guideEvent = submission!;

        if (!guideEvent.CanWithdraw)
        {
            SetError(localizer["Events_NotWithdrawable"].Value);
            return RedirectToAction(nameof(MySubmissions));
        }

        await guide.WithdrawEventAsync(guideEvent.Id);
        logger.LogInformation("User {UserId} withdrew barrio event '{Title}' ({EventId})", CurrentUserId, guideEvent.Title, eventId);

        SetSuccess(FormatEventFeedback("Events_Withdrawn", guideEvent.Title));
        return RedirectToAction(nameof(MySubmissions));
    }

    [HttpGet("Barrio/{slug}/BulkUpload/Template")]
    public async Task<IActionResult> BulkUploadTemplate(string slug)
    {
        var guideSettings = await guide.GetGuideSettingsAsync();
        var (error, camp, _) = await ResolveCampEventAsync(slug, guideSettings?.EventSettingsId);
        if (error is not null) return error;
        if (guideSettings is null) return NotFound();

        var bytes = await guide.BuildBulkUploadTemplateAsync(
            camp.Id, ResolveCampDisplayName(camp, guideSettings.EventSettingsId), guideSettings.EventSettingsId);
        return File(bytes, "text/csv", $"{slug}-events.csv");
    }

    [HttpPost("Barrio/{slug}/BulkUpload")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(1 * 1024 * 1024)]
    public async Task<IActionResult> BulkUploadImport(string slug, IFormFile? file)
    {
        var guideSettings = await guide.GetGuideSettingsAsync();
        var (error, camp, _) = await ResolveCampEventAsync(slug, guideSettings?.EventSettingsId);
        if (error is not null) return error;
        if (!IsSubmissionOpen(guideSettings))
        {
            SetError(localizer["Events_SubmissionWindowClosed"].Value);
            return RedirectToAction(nameof(MySubmissions));
        }

        if (file == null || file.Length == 0)
        {
            SetError(localizer["Events_UploadSelectCsv"].Value);
            return RedirectToAction(nameof(MySubmissions));
        }

        var eventSettings = await LoadBurnSettingsAsync(settingsService, guideSettings)
            ?? throw new InvalidOperationException("Event settings not configured.");
        var tz = eventSettings.TimeZone;

        BulkCsvParseResult parsed;
        try
        {
            using var reader = new StreamReader(file.OpenReadStream(), System.Text.Encoding.UTF8);
            parsed = BulkEventCsvParser.Parse(await reader.ReadToEndAsync());
        }
        catch (Exception ex)
        {
            if (ex is CsvHelper.CsvFormatException)
                logger.LogWarning("Bulk CSV parse failed for camp slug {Slug}: {Message}", slug, ex.Message);
            else
                logger.LogError(ex, "Bulk CSV parse failed for camp slug {Slug}: {Message}", slug, ex.Message);

            SetError(localizer["Events_Upload_ParseFailed"].Value);
            return RedirectToAction(nameof(MySubmissions));
        }

        if (parsed.Errors.Count > 0)
        {
            logger.LogWarning("Bulk CSV validation failed for camp slug {Slug}: {ErrorKeys}",
                slug, string.Join(", ", parsed.Errors.Select(parseError => parseError.Key)));
            var detail = string.Join(' ', parsed.Errors.Select(parseError => localizer[parseError.Key, parseError.Args].Value));
            SetError(localizer["Events_Upload_ParseErrorDetail", detail].Value);
            return RedirectToAction(nameof(MySubmissions));
        }
        var rows = parsed.Rows;

        if (rows.Count == 0)
        {
            SetError(localizer["Events_UploadNoRows"].Value);
            return RedirectToAction(nameof(MySubmissions));
        }

        var result = await guide.BulkImportAsync(
            camp.Id, CurrentUserId, rows,
            eventSettings.GateOpeningDate, eventSettings.EventEndOffset, tz, expectedEventId: eventSettings.Id);

        return BulkUploadResult(slug, CurrentUserId, camp.Id, result);
    }

    private IActionResult BulkUploadResult(string slug, Guid userId, Guid campId, BulkImportResult result)
    {
        if (result.RefusalKey is { } refusalKey)
        {
            SetError(localizer[refusalKey].Value);
            return RedirectToAction(nameof(MySubmissions));
        }
        if (result.HasErrors)
        {
            TempData[$"BulkErrors_{slug}"] = System.Text.Json.JsonSerializer.Serialize(result.Errors);
            return RedirectToAction(nameof(MySubmissions));
        }

        logger.LogInformation(
            "Bulk upload by user {UserId} for camp {CampId}: {Created} created, {Updated} updated.",
            userId, campId, result.CreatedCount, result.UpdatedCount);
        SetSuccess(localizer["Events_UploadComplete", result.CreatedCount, result.UpdatedCount]);
        return RedirectToAction(nameof(MySubmissions));
    }


    // camp is non-null at every call site; Slug is always set, so a name always resolves.
    private static string ResolveCampDisplayName(CampInfo camp, Guid? eventSettingsId) =>
        ResolveCampName(camp, eventSettingsId)!;

    private string FormatEventFeedback(string resourceKey, string title) =>
        localizer[resourceKey, title];

    private async Task<CampEventFormViewModel> BuildBarrioFormAsync(string slug, CampInfo camp, EventSettingsInfo burn)
    {
        var model = new CampEventFormViewModel
        {
            CampName = ResolveCampDisplayName(camp, burn.Id),
            CampSlug = slug,
            TimeZoneId = burn.TimeZoneId,
        };
        await PopulateDropdownsAsync(model, burn);
        return model;
    }
}
