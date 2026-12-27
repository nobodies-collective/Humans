using Humans.Events.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Humans.Events.Filters;

/// <summary>404 while the section is closed.</summary>
internal sealed class EventsFeatureFilter(IEventsSwitch events) : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        if (!events.IsOpen() && !context.Filters.OfType<AllowedWhileEventsClosedAttribute>().Any())
            context.Result = new NotFoundResult();
    }

    public void OnActionExecuted(ActionExecutedContext context) { }
}

/// <summary>For the settings saves: an admin must be able to open Events again.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class AllowedWhileEventsClosedAttribute : Attribute, IFilterMetadata;
