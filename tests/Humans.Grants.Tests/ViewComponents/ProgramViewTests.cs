using System.Globalization;
using System.Net;
using System.Resources;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using AwesomeAssertions;
using Humans.Base;
using Humans.Base.Extensions;
using Humans.Base.ViewComponents;
using Humans.Grants.Domain;
using Humans.Grants.Models;
using Humans.Grants.Services;
using Humans.Users.Contracts;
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

namespace Humans.Grants.Tests.ViewComponents;

public sealed class ProgramViewTests
{
    [HumansTheory]
    [Xunit.InlineData(false)]
    [Xunit.InlineData(true)]
    public async Task ProgramForm_Managers_RenderInOrder(bool form)
    {
        using var culture = new CultureScope("en");
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var missing = Guid.NewGuid();
        var issuer = Guid.NewGuid();
        var revoker = Guid.NewGuid();
        var users = Substitute.For<IUserService>();
        foreach (var (id, name) in new[] { (first, "First <script>&"), (second, "Second <b>&"),
                     (issuer, "Issuer <b>&"), (revoker, "Revoker <b>&"), })
            users.GetUserInfoAsync(id, Arg.Any<CancellationToken>()).Returns(
                UserInfo.Create(new User { Id = id, BurnerName = name }, [], [], null));
        var now = Instant.FromUtc(2027, 3, 1, 12, 0);
        var programId = Guid.NewGuid();
        var grant = new GrantInfo(Guid.NewGuid(), programId, "Program", "Entitlement", "Event",
            Guid.NewGuid(), null, null, now, issuer, null, now, revoker, "Reason");
        var program = new ProgramInfo(programId, "Program", "Entitlement", null, Guid.NewGuid(), "Event", new LocalDate(2027, 7, 1),
            GrantIssuer.Managers, null, null, GrantProgramStatus.Open,
            [first, second, missing], [grant]);
        object model = form ? ProgramFormViewModel.From(program) : new AdminProgramViewModel
        {
            Program = program,
            Today = new LocalDate(2027, 3, 1),
            CanAdminister = true,
            CanManage = true,
        };

        var html = await RenderAsync(form ? "Form" : "Program", model, users);
        var text = WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]*>", string.Empty, RegexOptions.NonBacktracking));
        var unknown = new ResourceManager(typeof(SharedResource)).GetString("Common_Unknown", CultureInfo.CurrentUICulture)!;
        foreach (var name in new[] { "First <script>&", "Second <b>&", unknown })
            html.Should().Contain(HtmlEncoder.Default.Encode(name));
        html.Should().NotContain("First <script>&").And.NotContain("Second <b>&");
        if (form)
        {
            foreach (var id in new[] { first, second, missing })
                html.Should().Contain($"name=\"ManagerUserIds\" value=\"{id}\"");
        }
        else
        {
            text.Should().Contain($"First <script>&, Second <b>&, {unknown}");
            html.Should().Contain(HtmlEncoder.Default.Encode("Issuer <b>&"));
            html.Should().Contain(HtmlEncoder.Default.Encode("Revoker <b>&"));
        }
    }

    [HumansTheory]
    [Xunit.InlineData(true)]
    [Xunit.InlineData(false)]
    public async Task ProgramGrants_ActionForms_OnlyInManagersDialogs(bool canManage)
    {
        using var culture = new CultureScope("en");
        var now = Instant.FromUtc(2027, 3, 1, 12, 0);
        var programId = Guid.NewGuid();
        var active = new GrantInfo(Guid.NewGuid(), programId, "Program", "Entitlement", "Event",
            Guid.NewGuid(), null, null, now, Guid.NewGuid(), null, null, null, null);
        var revoked = active with { Id = Guid.NewGuid(), RevokedAt = now, RevokedByUserId = Guid.NewGuid(), RevokeReason = "Moved <away>" };
        var program = new ProgramInfo(programId, "Program", "Entitlement", null, Guid.NewGuid(), "Event", new LocalDate(2027, 7, 1),
            GrantIssuer.Managers, null, null, GrantProgramStatus.Closed, [], [active, revoked]);

        var html = await RenderAsync("Program", new AdminProgramViewModel
        {
            Program = program,
            Today = new LocalDate(2027, 3, 1),
            CanAdminister = false,
            CanManage = canManage,
        }, Substitute.For<IUserService>());

        var rows = Regex.Matches(html, "<tr\\b[^>]*data-href=\"#(?<id>[^\"]+)\"[^>]*>.*?</tr>", RegexOptions.Singleline | RegexOptions.NonBacktracking);
        rows.Select(r => r.Groups["id"].Value).Should().Equal($"grant-{active.Id}", $"grant-{revoked.Id}");
        var parts = html.Split("class=\"modal fade record-dialog\"");
        parts.Select(part => Regex.Count(part, "<form\\b", RegexOptions.NonBacktracking)).Should().Equal(canManage ? [0, 2, 0] : [0, 0, 0]);
        parts[2].Should().Contain("Moved &lt;away&gt;");
    }

    [HumansTheory]
    [Xunit.InlineData("Form")]
    [Xunit.InlineData("Program")]
    public async Task Labels_EachPage_NameTheirField(string view)
    {
        using var culture = new CultureScope("en");
        var program = new ProgramInfo(Guid.NewGuid(), "Program", "Entitlement", null, Guid.NewGuid(), "Event", new LocalDate(2027, 7, 1),
            GrantIssuer.Managers, null, null, GrantProgramStatus.Open, [], []);
        object model = view is "Form" ? ProgramFormViewModel.From(program) : new AdminProgramViewModel
        {
            Program = program,
            Today = new LocalDate(2027, 3, 1),
            CanAdminister = true,
            CanManage = true,
        };

        var html = await RenderAsync(view, model, Substitute.For<IUserService>());

        // An aria-label beats a <label> for screen readers, so a labelled field must not have one.
        var page = await new HtmlParser().ParseDocumentAsync(html);
        page.QuerySelectorAll("label[for]")
            .Where(label => page.GetElementById(label.GetAttribute("for")!) is not { } field || field.HasAttribute("aria-label"))
            .Select(label => label.TextContent.Trim()).Should().BeEmpty();
    }

    private static async Task<string> RenderAsync(string page, object model, IUserService users)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(ProgramViewTests).Assembly.GetName().Name,
            EnvironmentName = "Testing",
        });
        builder.Services.AddLocalization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddControllersWithViews()
            .AddApplicationPart(typeof(GrantsResource).Assembly)
            .AddApplicationPart(typeof(HumanViewComponent).Assembly);
        builder.Services.AddSingleton(users);
        var url = Substitute.For<IUrlHelper>();
        url.Action(Arg.Any<UrlActionContext>()).Returns("/");
        var urls = Substitute.For<IUrlHelperFactory>();
        urls.GetUrlHelper(Arg.Any<ActionContext>()).Returns(url);
        builder.Services.AddSingleton(urls);
        await using var app = builder.Build();
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var result = services.GetRequiredService<IRazorViewEngine>()
            .GetView(null, $"/Views/GrantsAdmin/{page}.cshtml", isMainPage: false);
        result.Success.Should().BeTrue();
        var http = new DefaultHttpContext { RequestServices = services };
        var route = new RouteData();
        route.Values["controller"] = "GrantsAdmin";
        route.Values["action"] = page;
        var action = new ActionContext(http, route, new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
        var data = new ViewDataDictionary(services.GetRequiredService<IModelMetadataProvider>(), new ModelStateDictionary()) { Model = model };
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        var context = new ViewContext(action, result.View!, data,
            new TempDataDictionary(http, Substitute.For<ITempDataProvider>()), writer, new HtmlHelperOptions());
        await result.View!.RenderAsync(context);
        return writer.ToString();
    }
}
