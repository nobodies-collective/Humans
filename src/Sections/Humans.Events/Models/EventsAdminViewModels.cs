using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.ComponentModel.DataAnnotations;
using Humans.Base.Enums;
using Humans.Settings.Contracts;
using NodaTime;

namespace Humans.Events.Models;

internal sealed class GuideSettingsViewModel
{
    public Guid? Id { get; set; }

    [Required]
    [Display(Name = "Event Edition")]
    public Guid EventSettingsId { get; set; }

    [Required]
    [Display(Name = "Opens")]
    [BindRequired]
    public LocalDateTime SubmissionOpenAt { get; set; }

    [Required]
    [Display(Name = "Closes")]
    [BindRequired]
    public LocalDateTime SubmissionCloseAt { get; set; }

    public bool? SubmissionOverride { get; set; }
    /// <summary>Null when creating, or when a refused save shows the form again.</summary>
    public OpenState? SubmissionState { get; set; }

    [Required]
    [Display(Name = "Guide Published")]
    [BindRequired]
    public LocalDateTime GuidePublishAt { get; set; }

    [Required]
    [Range(0, 10000)]
    [Display(Name = "Max Print Slots")]
    [BindRequired]
    public int MaxPrintSlots { get; set; } = 100;

    public IReadOnlyList<EventSettingsInfo> AvailableEventSettings { get; set; } = [];
    public string? TimeZoneId { get; set; }
}

internal sealed class EventsSectionViewModel
{
    public LocalDateTime? OpensAt { get; set; }
    public LocalDateTime? ClosesAt { get; set; }
    public bool? Override { get; set; }
    public OpenState State { get; set; }
}

internal sealed record EventGuideSettingsTabViewModel(GuideSettingsViewModel Guide, EventsSectionViewModel Section);

internal sealed class EventCategoryFormViewModel
{
    public Guid? Id { get; set; }

    [Required]
    [MaxLength(60)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(60)]
    [RegularExpression(@"^[a-z0-9]+(?:-[a-z0-9]+)*$", ErrorMessage = "Slug must be URL-safe (lowercase letters, numbers, hyphens).")]
    public string Slug { get; set; } = string.Empty;

    [Display(Name = "Sensitive")]
    [BindRequired]
    public bool IsSensitive { get; set; }

    [Display(Name = "Active")]
    [BindRequired]
    public bool IsActive { get; set; } = true;

    [Display(Name = "Display Order")]
    [BindRequired]
    public int DisplayOrder { get; set; }
}

internal sealed class GuideVenueFormViewModel
{
    public Guid? Id { get; set; }

    [Required]
    [MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(120)]
    [Display(Name = "Location")]
    public string? LocationDescription { get; set; }

    [Display(Name = "Active")]
    [BindRequired]
    public bool IsActive { get; set; } = true;

    [Display(Name = "Display Order")]
    [BindRequired]
    public int DisplayOrder { get; set; }
}
