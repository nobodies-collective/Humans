using System.Globalization;
using Humans.Base.Authorization;
using Humans.DemoData.Host;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using JetBrains.Annotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;

namespace Humans.DemoData.Pages;

/// <summary>Who a page is written for, which decides whether it is translated.</summary>
internal enum Audience
{
    /// <summary>Anybody, or every member (<see cref="PolicyNames.AppAccess"/>): in all languages.</summary>
    Public,

    /// <summary>Whoever holds a role: in English.</summary>
    Restricted,
}

internal enum PageKind
{
    Page,
    File,

    /// <summary>JSON, for a script on a page.</summary>
    Data,
    Redirect,
}

/// <summary>
/// One address, and an <paramref name="Actor"/> who may open it, by the name the story gave them. <paramref name="Template"/>
/// is null when the address names no record. <paramref name="Shows"/> are words of the story the page must have: text, or
/// text by culture.
/// </summary>
[UsedImplicitly(ImplicitUseKindFlags.Access, ImplicitUseTargetFlags.WithMembers)]
internal sealed record DemoPage(string Action, string? Template, string Url, string Actor, Audience Audience, PageKind Kind, object? Shows = null);

internal sealed record PageGap(string Action, string Template, string Why);

/// <summary>
/// Everything the app answers to a GET, read from the app itself, so a new page is on the list by itself. An address that
/// names a record is filled in by <see cref="PageExamples"/>.
/// </summary>
internal sealed record PageCatalog(IReadOnlyList<DemoPage> Pages, IReadOnlyList<PageGap> Gaps)
{
    public const string Anonymous = "anonymous";

    /// <summary>Tools for development: opening one can change data.</summary>
    private static readonly string[] Excluded = ["DevLogin", "DevSeed"];

    public static async Task<PageCatalog> ReadAsync(DemoApp app, Cast cast)
    {
        var examples = new PageExamples(app, cast);
        // Several actions can answer the same address; the first one wins.
        var pages = new Dictionary<string, DemoPage>(StringComparer.OrdinalIgnoreCase);
        var gaps = new List<PageGap>();
        foreach (var action in app.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items.OfType<ControllerActionDescriptor>()
            .Where(a => !Excluded.Contains(a.ControllerName, StringComparer.Ordinal) && !IsApi(a) && AnswersGet(a)))
        {
            var name = $"{action.ControllerName}/{action.ActionName}";
            if (PlainUrl(action) is { } plain)
            {
                pages.TryAdd(plain, Plain(action, name, plain));
                continue;
            }

            var template = action.AttributeRouteInfo!.Template!;
            try
            {
                if (await examples.FindAsync(name) is { } example)
                {
                    var url = Fill(template, example.Values) + example.Query;
                    // The page itself is a frame around this part.
                    if (action.ControllerName is "Issues" && example.Kind is PageKind.Page)
                        url += "?partial=true";
                    pages.TryAdd(url, new DemoPage(name, template, url, example.Actor, example.Audience, example.Kind, example.Shows));
                }
                else
                {
                    gaps.Add(new PageGap(name, template, "nobody wrote an example"));
                }
            }
            catch (Exception ex)
            {
                // The rest of the list is still worth having; whoever needs it whole looks at the gaps.
                gaps.Add(new PageGap(name, template, ex.Message));
            }
        }

        return new PageCatalog([.. pages.Values.OrderBy(p => p.Audience).ThenBy(p => p.Url, StringComparer.OrdinalIgnoreCase)], gaps);
    }

    private static DemoPage Plain(ControllerActionDescriptor action, string name, string url)
    {
        var audience = AudienceOf(action.EndpointMetadata);
        // Asks for the permission inside the action, where the metadata doesn't show it.
        var mapAdmin = url.StartsWith("/CityPlanning/BarrioMap/Admin", StringComparison.OrdinalIgnoreCase);
        if (mapAdmin)
            audience = Audience.Restricted;
        var actor = action.ControllerName switch
        {
            "CityPlanning" when mapAdmin => NamedPeople.MapMaker,
            // Somebody who has no application of their own yet.
            "GovernanceApplications" when action.ActionName is "Create" => NamedPeople.Volunteer,
            "ConsentReviewQueue" => NamedPeople.ConsentAdmin,
            "Team" when audience is Audience.Restricted => NamedPeople.TeamsAdmin,
            "ShiftDashboard" or "Shifts" when audience is Audience.Restricted => NamedPeople.ShiftsAdmin,
            "EventsAdmin" or "EventsModeration" => NamedPeople.EventsAdmin,
            "StoreAdmin" => NamedPeople.StoreAdmin,
            "TicketsSalesAdmin" or "TicketsSupportAdmin" => NamedPeople.TicketsAdmin,
            "BudgetAdmin" or "Holded" or "Pleo" or "Stripe" => NamedPeople.Treasurer,
            // Sends whoever has no budget to edit on to the summary.
            "Budget" when action.ActionName is "Index" => NamedPeople.Treasurer,
            "AdminLegalDocuments" or "GovernanceBoardVoting" => NamedPeople.Chair,
            _ => audience is Audience.Public ? NamedPeople.Volunteer : NamedPeople.Founder,
        };
        return new DemoPage(name, Template: null, url, actor, audience, PageKind.Page);
    }

    private static bool IsApi(ControllerActionDescriptor action) => action.EndpointMetadata.OfType<ApiControllerAttribute>().Any();

    private static bool AnswersGet(ControllerActionDescriptor action)
    {
        var methods = action.ActionConstraints?.OfType<HttpMethodActionConstraint>().SelectMany(c => c.HttpMethods).ToList();
        return methods is null or [] || methods.Contains("GET", StringComparer.OrdinalIgnoreCase);
    }

    private static Audience AudienceOf(IList<object> metadata) =>
        metadata.OfType<IAllowAnonymous>().Any() || metadata.OfType<IAuthorizeData>().All(rule => string.IsNullOrEmpty(rule.Roles)
            && (string.IsNullOrEmpty(rule.Policy) || rule.Policy is PolicyNames.AppAccess))
            ? Audience.Public
            : Audience.Restricted;

    /// <summary>Null when a part of the address can't be left out.</summary>
    private static string? PlainUrl(ControllerActionDescriptor action)
    {
        if (action.AttributeRouteInfo?.Template is not { Length: > 0 } template)
            return action.ActionName is "Index" ? $"/{action.ControllerName}" : $"/{action.ControllerName}/{action.ActionName}";

        var segments = RoutePatternFactory.Parse(template).PathSegments;
        return segments.All(s => s.IsSimple && s.Parts[0] is RoutePatternLiteralPart or RoutePatternParameterPart { IsOptional: true } or RoutePatternParameterPart { Default: not null })
            ? "/" + string.Join('/', segments.Select(s => s.Parts[0]).OfType<RoutePatternLiteralPart>().Select(l => l.Content))
            : null;
    }

    private static string Fill(string template, object[] values)
    {
        var pattern = RoutePatternFactory.Parse(template);
        if (pattern.Parameters.Count != values.Length || pattern.PathSegments.Any(segment => !segment.IsSimple))
            throw new InvalidOperationException($"the example has {values.Length} values");
        var next = 0;
        return "/" + string.Join('/', pattern.PathSegments.Select(segment => segment.Parts[0] is RoutePatternLiteralPart literal
            ? literal.Content
            : Uri.EscapeDataString(Convert.ToString(values[next++], CultureInfo.InvariantCulture)!)));
    }
}
