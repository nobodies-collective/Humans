using Humans.Email.Contracts;
using Humans.Email.Models;
using Humans.Settings.Contracts;
using Microsoft.AspNetCore.Mvc;
using NodaTime;

namespace Humans.Email.ViewComponents;

/// <summary>The widget gallery's sample communication preferences.</summary>
internal sealed class EmailGalleryViewComponent(ISettingsService settings) : ViewComponent
{
    public IViewComponentResult Invoke() => View(new CommunicationPreferencesViewModel
    {
        Categories = CategoryPreferenceItem.ForActiveCategories(
            [new(MessageCategory.Marketing, false, true, "Profile", Instant.FromUtc(2026, 6, 1, 12, 0))],
            new HashSet<MessageCategory>()),
        TicketingEventName = settings.GetActiveEventSettings()?.EventName,
    });
}
