using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Humans.Camps.Models;

internal sealed class CampRoleDefinitionFormViewModel : IValidatableObject
{
    public Guid? Id { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(60, MinimumLength = 1)]
    [RegularExpression(
        @"^[a-z0-9]+(-[a-z0-9]+)*$",
        ErrorMessage = "Slug must be kebab-case: lowercase letters, digits, and hyphens; no leading, trailing, or consecutive hyphens.")]
    public string Slug { get; set; } = string.Empty;

    [StringLength(2000)]
    public string? Description { get; set; }

    [BindRequired]
    [Range(0, 100)]
    public int SlotCount { get; set; } = 1;

    /// <summary>Rows left blank or half filled are ignored.</summary>
    public List<CampRoleSizeStepRow> SizeSteps { get; set; } = [];

    [BindRequired]
    [Range(0, 100)]
    public int MinimumRequired { get; set; } = 1;

    [BindRequired]
    public int SortOrder { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext _)
    {
        if (MinimumRequired > ToInput().SizeSteps.Select(s => s.Places).Append(SlotCount).Max())
            yield return new ValidationResult(
                "Minimum required must be less than or equal to the most slots a camp can have.", [nameof(MinimumRequired)]);
    }

    public CampRoleDefinitionInput ToInput() => new(Name, Slug, Description, SlotCount, MinimumRequired, SortOrder)
    {
        SizeSteps = [.. SizeSteps.Where(s => s is { FromPeople: not null, Places: not null })
            .Select(s => new CampRoleSizeStep(s.FromPeople!.Value, s.Places!.Value))],
    };
}

internal sealed class CampRoleSizeStepRow
{
    [Range(1, 10000)]
    public int? FromPeople { get; set; }

    [Range(0, 100)]
    public int? Places { get; set; }
}
