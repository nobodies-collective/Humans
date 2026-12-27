using Humans.Events.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace Humans.Events.ViewComponents;

internal sealed class EventsGalleryViewComponent(IEventsSwitch events, IStringLocalizer<EventsResource> localizer) : ViewComponent
{
    public IViewComponentResult Invoke() => events.IsOpen()
        ? View(new EventsSearchResultViewModel(localizer["Events_Gallery_SampleTitle"].Value, localizer["Events_Gallery_SampleCategory"].Value))
        : Content(string.Empty);
}
