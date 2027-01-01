namespace Humans.Base.Models;

/// <summary>
/// The JS contract between <c>_FavouriteButton.cshtml</c> and <c>wwwroot/js/site.js</c>: the toggle goes through the
/// JSON API without a reload, so filters and scroll position survive.
/// </summary>
public sealed class FavouriteButtonModel
{
    /// <summary>
    /// The section's favourites API: GET lists <c>{ id, dayOffset }</c>, POST and DELETE take the id below it.
    /// </summary>
    public required string FavouritesUrl { get; init; }

    /// <summary>The favourited thing.</summary>
    public required Guid EventId { get; init; }

    /// <summary>Null = whole-event favourite.</summary>
    public int? DayOffset { get; init; }

    /// <summary>The state the heart is drawn in.</summary>
    public bool IsFavourited { get; init; }

    /// <summary>
    /// My Schedule: remove the row on un-favourite (after <see cref="ConfirmMessage"/>) instead of flipping the heart.
    /// </summary>
    public bool RemoveRow { get; init; }

    /// <summary>Asked before the click is sent; null asks nothing.</summary>
    public string? ConfirmMessage { get; init; }

    /// <summary>The heart's label when it adds.</summary>
    public required string AddTitle { get; init; }

    /// <summary>The heart's label when it removes.</summary>
    public required string RemoveTitle { get; init; }

    /// <summary>Used instead of <see cref="RemoveTitle"/> when <see cref="RemoveRow"/>.</summary>
    public string? RemoveRowTitle { get; init; }

    /// <summary>The toast when the click could not be saved.</summary>
    public required string ErrorMessage { get; init; }
}
