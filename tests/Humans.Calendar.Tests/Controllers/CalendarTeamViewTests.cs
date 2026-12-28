using System.Globalization;
using AwesomeAssertions;
using Humans.Base.Enums;
using Humans.Base.ViewComponents;
using Humans.Calendar.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using NSubstitute;

using Humans.Calendar.Controllers;
namespace Humans.Calendar.Tests.Controllers;

public sealed class CalendarTeamViewTests
{
    [HumansTheory]
    [Xunit.InlineData(false, false)]
    [Xunit.InlineData(false, true)]
    [Xunit.InlineData(true, false)]
    [Xunit.InlineData(true, true)]
    public async Task TeamSelector_UnavailableOwner_PreservesSelection(bool available, bool redisplay)
    {
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        var now = Instant.FromUtc(2026, 6, 1, 12, 0);
        var model = new CalendarEventFormViewModel
        {
            OwningTeamId = owner,
            TeamOptions = [new Humans.Teams.Contracts.TeamInfo(available ? owner : other,
                "Active team", null, "active", true, false, SystemTeamType.None,
                false, false, false, false, now, [])],
        };
        var state = new ModelStateDictionary();
        if (redisplay)
            state.SetModelValue(nameof(model.OwningTeamId), owner.ToString(), owner.ToString());
        var html = await RenderAsync("_CalendarEventFormFields", model, state);
        var select = System.Xml.Linq.XElement.Parse(html[html.IndexOf("<select", StringComparison.Ordinal)..(html.IndexOf("</select>", StringComparison.Ordinal) + "</select>".Length)]);
        var selected = select.Elements("option").Where(o => o.Attribute("selected") is not null).ToList();
        selected.Should().ContainSingle().Which.Attribute("value")!.Value.Should().Be(owner.ToString());
        select.Elements("option").Should().HaveCount(available ? 1 : 2);
    }

    [HumansFact]
    public async Task ViewPills_MonthSelected_KeepsRouteValues()
    {
        var teamId = Guid.NewGuid();
        var model = new CalendarMonthViewModel(new YearMonth(2027, 8), [], teamId, "Europe/Madrid");
        var urls = new List<UrlActionContext>();

        await RenderAsync("_CalendarViewPills", model, new ModelStateDictionary(), urls);

        var monthLinks = urls.Where(url => url.Action is nameof(CalendarController.Index) or nameof(CalendarController.List));
        monthLinks.Should().HaveCount(2).And.OnlyContain(url =>
            Equals(new RouteValueDictionary(url.Values)["year"], "2027") &&
            Equals(new RouteValueDictionary(url.Values)["month"], "8") &&
            Equals(new RouteValueDictionary(url.Values)["teamId"], teamId.ToString()));
    }

    private static async Task<string> RenderAsync(
        string page, object model, ModelStateDictionary state, List<UrlActionContext>? actions = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(CalendarTeamViewTests).Assembly.GetName().Name,
            EnvironmentName = "Testing",
        });
        builder.Services.AddLocalization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddControllersWithViews()
            .AddApplicationPart(typeof(CalendarController).Assembly)
            .AddApplicationPart(typeof(HumanViewComponent).Assembly);
        var url = Substitute.For<IUrlHelper>();
        url.Action(Arg.Any<UrlActionContext>()).Returns(call =>
        {
            actions?.Add(call.Arg<UrlActionContext>());
            return "/";
        });
        var urls = Substitute.For<IUrlHelperFactory>();
        urls.GetUrlHelper(Arg.Any<ActionContext>()).Returns(url);
        builder.Services.AddSingleton(urls);
        builder.Services.AddSingleton<Base.Interfaces.IOrgTimeZone>(FixedOrgTimeZone.Madrid);
        await using var app = builder.Build();
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var result = services.GetRequiredService<IRazorViewEngine>()
            .GetView(null, $"/Views/Calendar/{page}.cshtml", isMainPage: false);
        result.Success.Should().BeTrue();
        var http = new DefaultHttpContext { RequestServices = services };
        var route = new RouteData();
        route.Values["controller"] = "Calendar";
        route.Values["action"] = page;
        var action = new ActionContext(http, route, new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
        var data = new ViewDataDictionary(services.GetRequiredService<IModelMetadataProvider>(), state) { Model = model };
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        var context = new ViewContext(action, result.View!, data,
            new TempDataDictionary(http, Substitute.For<ITempDataProvider>()), writer, new HtmlHelperOptions());
        await result.View!.RenderAsync(context);
        return writer.ToString();
    }
}
