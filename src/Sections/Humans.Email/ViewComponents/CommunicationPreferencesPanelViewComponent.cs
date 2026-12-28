using Humans.Email.Contracts;
using Humans.Email.Models;
using Humans.Email.Services;
using Humans.Settings.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Email.ViewComponents;

internal sealed class CommunicationPreferencesPanelViewComponent(
    ICommunicationPreferenceManagement commPrefService,
    IEnumerable<ICommunicationPreferenceLock> locks,
    ISettingsService settings) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(Guid userId, bool readOnly = false)
    {
        var prefs = await commPrefService.GetPreferencesReadOnlyAsync(userId);
        var locked = await CommunicationPreferenceService.GetLockedCategoriesAsync(locks, userId);

        return View(new CommunicationPreferencesViewModel
        {
            Categories = CategoryPreferenceItem.ForActiveCategories(prefs, locked),
            ReadOnly = readOnly,
            TicketingEventName = settings.GetActiveEventSettings()?.EventName,
        });
    }
}
