using System.Security.Claims;
using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Audit.ViewComponents;
using Humans.Base.Interfaces;
using Humans.Base.ViewComponents;
using Humans.Holded.Contracts;
using Humans.Holded.Models;
using Humans.Holded.Services;
using Microsoft.AspNetCore.Authorization;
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

namespace Humans.Holded.Tests;

public sealed class HoldedSummaryViewTests
{
    [HumansFact]
    public async Task Index_SkippedNightlySync_RendersHistory()
    {
        var viewer = Substitute.For<IAuditViewerService>();
        var entry = new AuditEntry(
            Id: Guid.NewGuid(), OccurredAt: Instant.FromUtc(2026, 12, 3, 3, 0),
            Action: HoldedAuditActions.HoldedNightlySyncSkipped,
            ActorUserId: null, ActorDisplayName: null,
            SubjectType: HoldedAuditActions.SyncSubjectType, SubjectId: Guid.Empty,
            PersonUserId: null, PersonDisplayName: null, TeamId: null, TeamName: null,
            TeamSlug: null, TargetId: null, TargetType: null,
            Description: "Nightly Holded ledger sweep skipped because another sync was already running.",
            JobName: "Holded nightly sync", Kept: AuditKept.RetentionPeriod);
        viewer.GetFilteredAsync(Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<Guid?>(),
                Arg.Any<IReadOnlyList<string>?>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns([entry]);

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(HoldedSummaryViewTests).Assembly.GetName().Name,
            EnvironmentName = "Testing",
        });
        builder.Services.AddLocalization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton(viewer);
        var zone = Substitute.For<IOrgTimeZone>();
        zone.Zone.Returns(DateTimeZone.Utc);
        builder.Services.AddSingleton(zone);
        var authorization = Substitute.For<IAuthorizationService>();
        authorization.AuthorizeAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<object?>(), Arg.Any<string>())
            .Returns(AuthorizationResult.Success());
        builder.Services.AddSingleton(authorization);
        builder.Services.AddControllersWithViews()
            .AddApplicationPart(typeof(HoldedNightlySync).Assembly)
            .AddApplicationPart(typeof(AuditLogViewComponent).Assembly)
            .AddApplicationPart(typeof(HumanViewComponent).Assembly);
        var url = Substitute.For<IUrlHelper>();
        url.Action(Arg.Any<UrlActionContext>()).Returns("/Holded");
        var urls = Substitute.For<IUrlHelperFactory>();
        urls.GetUrlHelper(Arg.Any<ActionContext>()).Returns(url);
        builder.Services.AddSingleton(urls);
        await using var app = builder.Build();
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var view = services.GetRequiredService<IRazorViewEngine>()
            .GetView(null, "/Views/Holded/Index.cshtml", isMainPage: false);
        view.Success.Should().BeTrue();
        var http = new DefaultHttpContext { RequestServices = services };
        services.GetRequiredService<IHttpContextAccessor>().HttpContext = http;
        var route = new RouteData();
        route.Values["controller"] = "Holded";
        route.Values["action"] = "Index";
        var action = new ActionContext(http, route, new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
        var data = new ViewDataDictionary(services.GetRequiredService<IModelMetadataProvider>(), new ModelStateDictionary())
        {
            Model = new HoldedSummary(true, null, 2000,
                [
                    new HoldedSyncStateRow("Ledger", "Idle", Instant.FromUtc(2026, 12, 2, 3, 0), "Unreconciled: 57200001", 500),
                    new HoldedSyncStateRow("Contacts", "Error", null, "Holded did not answer", 0),
                    new HoldedSyncStateRow("Bank movements", "Idle", null, null, 3, "t1",
                        new HoldedTreasuryAccountInfo("t1", "Sabadell", IsGateway: false, 57200001)),
                    new HoldedSyncStateRow("Bank movements", "Idle", null, null, 3, "t2-closed"),
                ],
                500, 100, 10, 0),
        };
        using var writer = new StringWriter();
        var context = new ViewContext(action, view.View!, data,
            new TempDataDictionary(http, Substitute.For<ITempDataProvider>()), writer, new HtmlHelperOptions());
        await view.View!.RenderAsync(context);
        var html = writer.ToString();

        html.Should().Contain(">Sabadell</a>").And.NotContain(">t1<")
            .And.Contain("no name from Holded").And.Contain("t2-closed")
            .And.Contain("Last sync failed: Contacts.").And.NotContain("Holded did not answer").And.NotContain("Unreconciled");
        html.Should().Contain("Skipped nightly syncs").And.Contain(entry.Description)
            .And.Contain("Holded nightly sync").And.Contain("datetime=\"2026-12-03T03:00:00Z\"");
        await viewer.Received(1).GetFilteredAsync(HoldedAuditActions.SyncSubjectType, null, null,
            Arg.Is<IReadOnlyList<string>?>(names => names != null
                && names.SequenceEqual(new[] { HoldedAuditActions.HoldedNightlySyncSkipped.Name })),
            10, false, Arg.Any<CancellationToken>());
        await File.WriteAllTextAsync(Path.Combine(Path.GetTempPath(), "humans-holded-summary.html"), html,
            Xunit.TestContext.Current.CancellationToken);
    }
}
