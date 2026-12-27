using Humans.Events.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Humans.Events.Filters;

/// <summary>404 while the section is closed.</summary>
internal sealed class EventsFeatureFilter(IEventsSwitch events) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.Filters.OfType<AllowedWhileEventsClosedAttribute>().Any()
            || await events.IsOpenAsync(context.HttpContext.RequestAborted))
            await next();
        else
            context.Result = new NotFoundResult();
    }
}

/// <summary>For the settings saves: an admin must be able to open Events again.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class AllowedWhileEventsClosedAttribute : Attribute, IFilterMetadata;
