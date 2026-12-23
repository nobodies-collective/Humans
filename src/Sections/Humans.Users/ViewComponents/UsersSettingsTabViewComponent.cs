using Humans.Users.Models;
using Humans.Users.Services;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Users.ViewComponents;

/// <summary>No check here: the tab is contributed with UsersPolicies.Manage, so composition already hides it.</summary>
internal sealed class UsersSettingsTabViewComponent(UnfinishedSignupService unfinishedSignups) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var settings = await unfinishedSignups.GetSettingsAsync();
        return View(new SignupReminderSettingsViewModel
        {
            FirstReminderDays = settings.FirstReminderDays,
            SecondReminderDays = settings.SecondReminderDays,
            FinalWarningDays = settings.FinalWarningDays,
            DeletionDays = settings.DeletionDays,
        });
    }
}
