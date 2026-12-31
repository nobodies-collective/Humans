using System.ComponentModel.DataAnnotations;

namespace Humans.Email.Models;

internal sealed class NewsletterSignupViewModel
{
    [Required(ErrorMessage = "Validation_Required")]
    [EmailAddress(ErrorMessage = "Validation_EmailAddress")]
    [StringLength(256, ErrorMessage = "Validation_MaxLength")]
    public string Email { get; set; } = string.Empty;

    /// <summary>Hidden on the page: only a bot fills it in.</summary>
    public string? Website { get; set; }
}
