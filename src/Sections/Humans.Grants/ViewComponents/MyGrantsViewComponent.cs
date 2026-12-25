using Humans.Base.Interfaces;
using Humans.Base.Enums;
using Humans.Base.Extensions;
using Humans.Grants.Services;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Grants.ViewComponents;

/// <summary>
/// Renders only on the viewer's own profile. Shows active grants and ones that ended this year or later.
/// </summary>
internal sealed class MyGrantsViewComponent(IGrantManagement grants, IOrgTimeZone orgTimeZone) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(Guid userId, ProfileCardViewMode viewMode)
    {
        if (viewMode != ProfileCardViewMode.Self
            || UserClaimsPrincipal.GetUserId() != userId)
            return Content(string.Empty);

        var today = grants.Today;
        var mine = (await grants.GetGrantsForUserAsync(userId))
            .Where(g => g.State(today) == GrantState.Active || EndedIn(g) >= today.Year)
            .OrderBy(g => g.State(today)).ThenByDescending(g => g.IssuedAt)
            .ToList();
        if (mine.Count == 0) return Content(string.Empty);

        return View(new GrantsCardViewModel(mine, today, new HashSet<Guid>()));
    }

    /// <summary>Its revocation, else its expiry.</summary>
    private int? EndedIn(GrantInfo grant) =>
        grant.RevokedAt is { } revoked ? revoked.InZone(orgTimeZone.Zone).Year : grant.ExpiresOn?.Year;
}
