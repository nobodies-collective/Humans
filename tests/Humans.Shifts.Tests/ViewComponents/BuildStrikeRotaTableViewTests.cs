using System.Text.RegularExpressions;
using AwesomeAssertions;
using Humans.Base.Extensions;
using Humans.Base.ViewComponents;
using Humans.Shifts.Contracts;
using Humans.Shifts.Models;
using Humans.Shifts.Services;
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
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Shifts.Tests.ViewComponents;

public class BuildStrikeRotaTableViewTests
{
    private const int EndedDay = 7;
    private const int OpenDay = 8;
    private static readonly Instant Now = Instant.FromUtc(2026, 7, 15, 12, 0);

    [HumansFact]
    public async Task RangePicker_EndedDay_NotOffered()
    {
        var html = await RenderAsync(ShiftSignupInteraction.FormPost);

        html.Should().NotContain($"<option value=\"{EndedDay}\"");
        Regex.Count(html, $"<option value=\"{OpenDay}\"", RegexOptions.NonBacktracking).Should().Be(2);
    }

    [HumansTheory]
    [Xunit.InlineData(false, true)]
    [Xunit.InlineData(true, false)]
    public async Task ToggleButton_EndedDay_DisabledUnlessSignedUp(bool signedUp, bool disabled)
    {
        var html = await RenderAsync(ShiftSignupInteraction.InstantToggle, signedUp);

        var buttons = Regex.Matches(html, "<button[^>]*>", RegexOptions.NonBacktracking);
        buttons.Should().HaveCount(2);
        buttons[0].Value.Contains(" disabled", StringComparison.Ordinal).Should().Be(disabled);
        buttons[1].Value.Should().NotContain(" disabled");
    }

    private static async Task<string> RenderAsync(ShiftSignupInteraction interaction, bool signedUpForEnded = false)
    {
        using var culture = new CultureScope("en");
        var rota = new RotaInfo(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Strike", null, null,
            ShiftPriority.Normal, SignupPolicy.Public, RotaPeriod.Strike, true, []);
        var ended = Day(rota.Id, EndedDay, Now - Duration.FromHours(1));
        var open = Day(rota.Id, OpenDay, Now + Duration.FromHours(23));
        var model = new BuildStrikeRotaTableViewModel
        {
            RotaGroup = new RotaShiftGroup { Rota = rota, Shifts = [ended, open] },
            EventSettings = new BurnSettingsInfo(rota.EventSettingsId, "Event", 2026, "Europe/Madrid",
                new LocalDate(2026, 7, 7), -14, 6, 14, -14, -7, -3, 7,
                new Dictionary<int, int>(), null, null, true),
            UserSignupShiftIds = signedUpForEnded ? [ended.Shift.Id] : [],
            Interaction = interaction,
        };

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(BuildStrikeRotaTableViewTests).Assembly.GetName().Name,
            EnvironmentName = "Testing",
        });
        builder.Services.AddLocalization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton<IClock>(new FakeClock(Now));
        var url = Substitute.For<IUrlHelper>();
        url.Action(Arg.Any<UrlActionContext>()).Returns("/");
        var urls = Substitute.For<IUrlHelperFactory>();
        urls.GetUrlHelper(Arg.Any<ActionContext>()).Returns(url);
        builder.Services.AddSingleton(urls);
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(HumanViewComponent).Assembly)
            .AddApplicationPart(typeof(ShiftsResource).Assembly);
        await using var app = builder.Build();
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var result = services.GetRequiredService<IRazorViewEngine>()
            .GetView(null, "/Views/Shared/_BuildStrikeRotaTable.cshtml", isMainPage: false);
        result.Success.Should().BeTrue();
        var http = new DefaultHttpContext { RequestServices = services };
        var action = new ActionContext(http, new RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
        var data = new ViewDataDictionary(services.GetRequiredService<IModelMetadataProvider>(), new ModelStateDictionary())
        {
            Model = model,
        };
        using var writer = new StringWriter();
        var context = new ViewContext(action, result.View!, data,
            new TempDataDictionary(http, Substitute.For<ITempDataProvider>()), writer, new HtmlHelperOptions());
        await result.View!.RenderAsync(context);
        return writer.ToString();
    }

    private static ShiftDisplayItem Day(Guid rotaId, int dayOffset, Instant end) => new()
    {
        Shift = new ShiftInfo(Guid.NewGuid(), rotaId, null, dayOffset, new LocalTime(8, 0), 8, 1, 5, false, true, false),
        AbsoluteStart = end - Duration.FromHours(8),
        AbsoluteEnd = end,
        RemainingSlots = 5,
    };
}
