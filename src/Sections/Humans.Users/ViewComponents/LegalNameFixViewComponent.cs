using Humans.Users.Contracts;
using Humans.Users.Models;
using Humans.Users.Services;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Users.ViewComponents;

/// <summary>The consent review page's button that asks someone to fix their legal name.</summary>
/// <remarks>Internal: invoked by Type through the user-parts slot, not a <c>&lt;vc:&gt;</c> tag helper.</remarks>
internal sealed class LegalNameFixViewComponent(IUserService users, LegalNameService legalNames) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(Guid userId)
    {
        if (!await legalNames.CanReviewAsync()
            || await users.GetUserInfoAsync(userId) is not { IsTombstone: false, HasRequiredNameFields: true } person)
            return Content(string.Empty);

        return View(new LegalNameFixViewModel(person.Id, await legalNames.GetReviewAsync(person.Id) is { FixAsked: true }));
    }
}
