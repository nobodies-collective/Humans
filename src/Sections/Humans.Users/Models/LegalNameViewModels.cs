using System.ComponentModel.DataAnnotations;

namespace Humans.Users.Models;

/// <summary>The member's own request to change a locked legal name, on <c>/Profile/Me/LegalName</c>.</summary>
internal sealed class LegalNameChangeViewModel
{
    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(LegalNameRequest.NameMaxLength, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Legal First Name")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(LegalNameRequest.NameMaxLength, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Legal Last Name(s)")]
    public string LastName { get; set; } = string.Empty;

    /// <summary>Set by the controller, never bound.</summary>
    public string CurrentName { get; set; } = string.Empty;

    /// <inheritdoc cref="CurrentName"/>
    public string? RequestedName { get; set; }
}

internal sealed record LegalNamesViewModel(IReadOnlyList<LegalNameRow> Rows);

internal sealed record LegalNameRow(LegalNameRequest Request, string CurrentName);
