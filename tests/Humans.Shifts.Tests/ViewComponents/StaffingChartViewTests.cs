using AwesomeAssertions;
using Humans.Base.Extensions;
using Humans.Base.ViewComponents;
using Humans.Shifts.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Humans.Shifts.Tests.ViewComponents;

public class StaffingChartViewTests
{
    [HumansFact]
    public async Task Chart_PeriodWithoutPlaces_NeitherDrawnNorScripted()
    {
        List<DailyStaffingData> days =
        [
            new("Mon Mar 1", ConfirmedCount: 0, TotalSlots: 0, MinSlots: 0, Period: "Set-up"),
            new("Tue Mar 9", ConfirmedCount: 1, TotalSlots: 4, MinSlots: 2, Period: "Event"),
        ];

        var html = await RenderAsync((days, "chart"));

        // Drawing on a canvas that is not there throws, and the charts after it stay blank.
        html.Should().NotContain("chart_Setup");
        html.Should().Contain("<canvas id=\"chart_Event\"").And.Contain("render_chart_Event");
    }

    private static async Task<string> RenderAsync((List<DailyStaffingData> Data, string ChartId) model)
    {
        using var culture = new CultureScope("en");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(StaffingChartViewTests).Assembly.GetName().Name,
            EnvironmentName = "Testing",
        });
        builder.Services.AddLocalization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(HumanViewComponent).Assembly)
            .AddApplicationPart(typeof(ShiftsResource).Assembly);
        await using var app = builder.Build();
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var result = services.GetRequiredService<IRazorViewEngine>()
            .GetView(null, "/Views/Shared/_StaffingChart.cshtml", isMainPage: false);
        result.Success.Should().BeTrue();
        var http = new DefaultHttpContext { RequestServices = services };
        var action = new ActionContext(http, new RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
        var data = new ViewDataDictionary(services.GetRequiredService<IModelMetadataProvider>(), new ModelStateDictionary())
        {
            Model = model,
        };
        using var writer = new StringWriter();
        await result.View!.RenderAsync(new ViewContext(action, result.View!, data,
            new TempDataDictionary(http, Substitute.For<ITempDataProvider>()), writer, new HtmlHelperOptions()));
        return writer.ToString();
    }
}
