using System.ComponentModel.DataAnnotations;
using Humans.Base.Extensions;
using Humans.Email.Contracts;
using Humans.Email.Services;

namespace Humans.Email.Models;

internal sealed class NewsletterSignupViewModel
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [StringLength(256)]
    public string? Name { get; set; }

    public string Language { get; set; } = CultureCatalog.DefaultCultureCode;

    public List<MessageCategory> Categories { get; set; } = [];

    public static IReadOnlyList<MessageCategory> Choices { get; } =
        [.. MessageCategoryExtensions.ActiveCategories.Where(c => !c.IsAlwaysOn())];

    /// <summary>Ticked as a new account's preferences read, so Marketing starts unticked.</summary>
    public static NewsletterSignupViewModel Default() =>
        new() { Categories = [.. Choices.Where(c => !c.DefaultOptedOut())] };
}
