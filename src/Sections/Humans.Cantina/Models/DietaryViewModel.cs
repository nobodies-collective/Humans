using System.ComponentModel.DataAnnotations;
using Humans.Cantina.Contracts;
using Humans.Cantina.Domain;

namespace Humans.Cantina.Models;

internal sealed class DietaryViewModel
{
    [Required(ErrorMessage = "Validation_Required")]
    public string DietaryPreference { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Validation_MaxLength")]
    public string? DietaryPreferenceOtherText { get; set; }

    public List<string> Allergies { get; set; } = [];

    [StringLength(500, ErrorMessage = "Validation_MaxLength")]
    public string? AllergyOtherText { get; set; }

    public List<string> Intolerances { get; set; } = [];

    [StringLength(500, ErrorMessage = "Validation_MaxLength")]
    public string? IntoleranceOtherText { get; set; }

    /// <summary><c>"shifts"</c> (the /Shifts banner) or Home.</summary>
    public string? ReturnAction { get; set; }

    /// <summary>The answers are then ignored.</summary>
    public bool DeclineToAnswer { get; set; }

    public bool DeclinedToAnswer { get; set; }

    public static DietaryViewModel FromProfile(DietaryProfileInfo? profile) => profile is null ? new() : new()
    {
        DeclinedToAnswer = profile.DeclinedToAnswer,
        DietaryPreference = profile.DietaryPreference ?? string.Empty,
        DietaryPreferenceOtherText = profile.DietaryPreferenceOtherText,
        Allergies = [.. profile.Allergies],
        AllergyOtherText = profile.AllergyOtherText,
        Intolerances = [.. profile.Intolerances],
        IntoleranceOtherText = profile.IntoleranceOtherText,
    };

    /// <summary>As given; the service normalizes them.</summary>
    public DietaryProfileInfo ToAnswers(Guid userId) => new(
        userId, DietaryPreference, Allergies, AllergyOtherText, Intolerances, IntoleranceOtherText,
        DietaryPreferenceOtherText: DietaryPreferenceOtherText);

    public bool PreferenceIsOther =>
        string.Equals(DietaryPreference, DietaryOptions.OtherOption, StringComparison.Ordinal);

    public bool OtherPreferenceWithoutText =>
        PreferenceIsOther && string.IsNullOrWhiteSpace(DietaryPreferenceOtherText);

    public bool OtherAllergyWithoutText =>
        Allergies.Contains(DietaryOptions.OtherOption) && string.IsNullOrWhiteSpace(AllergyOtherText);

    public bool OtherIntoleranceWithoutText =>
        Intolerances.Contains(DietaryOptions.OtherOption) && string.IsNullOrWhiteSpace(IntoleranceOtherText);
}
