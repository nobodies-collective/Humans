using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Humans.DemoData.Host;

/// <summary>
/// Says on every answer which action gave it, to whom and in what language, so a check can tell the page it asked for from
/// a sign-in, a refusal or an error page. Only the demo's app has it, which also makes it the proof that a page is one.
/// </summary>
internal sealed class AnswerHeaders : IResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        var headers = context.HttpContext.Response.Headers;
        var route = context.RouteData.Values;
        headers["X-Screen-Culture"] = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        headers["X-Screen-Action"] = $"{route["controller"]}/{route["action"]}";
        headers["X-Screen-Result"] = context.Result.GetType().Name;
        headers["X-Screen-Actor"] = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
    }

    public void OnResultExecuted(ResultExecutedContext context) { }
}
