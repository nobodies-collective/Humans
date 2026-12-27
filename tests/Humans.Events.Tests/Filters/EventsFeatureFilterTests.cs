using AwesomeAssertions;
using Humans.Events.Controllers;
using Humans.Events.Filters;
using Humans.Events.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using NSubstitute;
using Xunit;

namespace Humans.Events.Tests.Filters;

public sealed class EventsFeatureFilterTests
{
    [HumansTheory]
    [InlineData(nameof(EventsAdminController.SaveSection), false)]
    [InlineData(nameof(EventsAdminController.SaveSettings), false)]
    [InlineData(nameof(EventsAdminController.Categories), true)]
    public void OnActionExecuting_EventsClosed_BlocksAllButSettings(string action, bool blocked)
    {
        var eventsSwitch = Substitute.For<IEventsSwitch>();
        eventsSwitch.IsOpen().Returns(false);
        var filters = typeof(EventsAdminController).GetMethods()
            .First(m => string.Equals(m.Name, action, StringComparison.Ordinal))
            .GetCustomAttributes(true).OfType<IFilterMetadata>().ToList();
        var context = new ActionExecutingContext(
            new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()),
            filters, new Dictionary<string, object?>(StringComparer.Ordinal), new object());

        new EventsFeatureFilter(eventsSwitch).OnActionExecuting(context);

        (context.Result is NotFoundResult).Should().Be(blocked);
    }
}
