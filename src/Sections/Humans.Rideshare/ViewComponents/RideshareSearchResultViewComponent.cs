using Humans.Rideshare.Services;
using Humans.Settings.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Rideshare.ViewComponents;

internal sealed class RideshareSearchResultViewComponent(IRideshareService rideshare, ISettingsService settings) : ViewComponent
{
    /// <summary>From the cached board: a row costs no query. Renders nothing when the ride or request is gone.</summary>
    public async Task<IViewComponentResult> InvokeAsync(Guid key)
    {
        var snapshot = await rideshare.GetSnapshotAsync(settings.GetActiveEventSettings()?.Id);
        var ride = snapshot.Trips.FirstOrDefault(t => t.Id == key);
        var request = snapshot.Requests.FirstOrDefault(r => r.Id == key);
        return ride is null && request is null
            ? Content(string.Empty)
            : View(new RideshareSearchResultViewModel(ride, request));
    }
}

/// <summary>Exactly one of the two is set.</summary>
internal sealed record RideshareSearchResultViewModel(TripView? Ride, RequestView? Request);
