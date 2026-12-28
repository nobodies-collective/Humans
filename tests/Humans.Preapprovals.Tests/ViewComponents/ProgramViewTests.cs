using System.Globalization;
using System.Net;
using System.Resources;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Humans.Base;
using Humans.Base.Extensions;
using Humans.Base.ViewComponents;
using Humans.Finance.Contracts;
using Humans.Preapprovals.Domain;
using Humans.Preapprovals.Models;
using Humans.Preapprovals.Services;
using Humans.Users.Contracts;
using Humans.Preapprovals.Contracts;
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
using Microsoft.Extensions.Primitives;
using NodaTime;
using NSubstitute;

namespace Humans.Preapprovals.Tests.ViewComponents;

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
        var grant = new GrantInfo(Guid.NewGuid(), programId, "Program",
            Guid.NewGuid(), null, 20m, GrantStatus.Open, null, null, issuer, now, null,
            new LocalDate(2027, 5, 1), now, now);
        var program = new ProgramInfo(programId, "Program", null, ProgramKind.FixedPerPerson,
            20m, null, 62900001, false, new LocalDate(2027, 5, 1), ProgramStatus.Open,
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

        }
    }

    [HumansTheory]
    [Xunit.InlineData("en")]
    [Xunit.InlineData("es")]
    [Xunit.InlineData("de")]
    [Xunit.InlineData("it")]
    [Xunit.InlineData("fr")]
    [Xunit.InlineData("ca")]
    [Xunit.InlineData("nl")]
    public async Task AmountForms_PostedValues_PreserveAmount(string cultureName)
    {
        using var culture = new CultureScope(cultureName);
        using var assertions = new AssertionScope();
        var now = Instant.FromUtc(2027, 3, 1, 12, 0);
        var programId = Guid.NewGuid();
        var application = new GrantInfo(Guid.NewGuid(), programId, "Program", Guid.NewGuid(), null,
            12.34m, GrantStatus.Applied, null, 12.34m, null, null, null,
            new LocalDate(2027, 5, 1), now, now);
        var grant = application with { Id = Guid.NewGuid(), Status = GrantStatus.Open };
        var program = new ProgramInfo(programId, "Program", null, ProgramKind.PerGrantAmount,
            null, 12.34m, 62900001, true, new LocalDate(2027, 5, 1), ProgramStatus.Open, [], [application, grant]);
        var users = Substitute.For<IUserService>();
        var registrations = new ServiceCollection().AddLogging();
        registrations.AddControllers();
        using var services = registrations.BuildServiceProvider();
        var pages = new (string Page, object Model, string Controller)[]
        {
            ("Program", new AdminProgramViewModel
            {
                Program = program, Today = new LocalDate(2027, 3, 1), CanAdminister = true, CanManage = true,
            }, "PreapprovalsAdmin"),
            ("Form", ProgramFormViewModel.From(program with { PerPersonAmount = 12.34m }), "PreapprovalsAdmin"),
            ("Program", new MemberProgramViewModel
            {
                Program = program, Today = new LocalDate(2027, 3, 1), MyGrants = [application], Form = new(),
            }, "Preapprovals"),
        };
        var tested = 0;
        foreach (var (page, model, controller) in pages)
        {
            var html = await RenderAsync(page, model, users, controller);
            foreach (Match form in Regex.Matches(html, "<form\\b[^>]*>.*?</form>", RegexOptions.Singleline | RegexOptions.NonBacktracking))
            {
                var inputs = Regex.Matches(form.Value, "<input\\b[^>]*>", RegexOptions.NonBacktracking)
                    .Select(input => Regex.Matches(input.Value, "(?<name>[\\w-]+)=\"(?<value>[^\"]*)\"", RegexOptions.NonBacktracking)
                        .ToDictionary(a => a.Groups["name"].Value, a => WebUtility.HtmlDecode(a.Groups["value"].Value), StringComparer.Ordinal))
                    .ToList();
                var fields = new Dictionary<string, StringValues>(StringComparer.Ordinal);
                foreach (var input in inputs.Where(i => i.ContainsKey("name")))
                {
                    var name = input["name"];
                    fields[name] = StringValues.Concat(fields.GetValueOrDefault(name), input.GetValueOrDefault("value", ""));
                }
                foreach (var input in inputs.Where(i => string.Equals(i.GetValueOrDefault("type"), "number", StringComparison.Ordinal)))
                {
                    var name = input["name"];
                    var value = input.GetValueOrDefault("value", "");
                    if (value.Length > 0)
                        value.Should().Be("12.34", $"{controller}/{page} must render a valid HTML number in {cultureName}");
                    fields[name] = value.Length == 0 ? "12.34" : value;
                    var metadata = services.GetRequiredService<IModelMetadataProvider>().GetMetadataForType(typeof(decimal?));
                    var binder = services.GetRequiredService<IModelBinderFactory>().CreateBinder(new ModelBinderFactoryContext { Metadata = metadata });
                    var action = new ActionContext { HttpContext = new DefaultHttpContext { RequestServices = services } };
                    var binding = DefaultModelBindingContext.CreateBindingContext(action,
                        new FormValueProvider(BindingSource.Form, new FormCollection(fields), CultureInfo.CurrentCulture),
                        metadata, bindingInfo: null, modelName: name);
                    await binder.BindModelAsync(binding);
                    binding.Result.IsModelSet.Should().BeTrue();
                    binding.Result.Model.Should().Be(12.34m, $"{controller}/{page} must preserve the posted amount in {cultureName}");
                    tested++;
                }
            }
        }
        tested.Should().Be(6);
    }

    [HumansTheory]
    [Xunit.InlineData(true)]
    [Xunit.InlineData(false)]
    public async Task ProgramPage_ActionForms_OnlyInManagersDialogs(bool canManage)
    {
        using var culture = new CultureScope("en");
        var now = Instant.FromUtc(2027, 3, 1, 12, 0);
        var programId = Guid.NewGuid();
        var application = new GrantInfo(Guid.NewGuid(), programId, "Program", Guid.NewGuid(), null,
            12.34m, GrantStatus.Applied, "Why I need it", 12.34m, null, null, null,
            new LocalDate(2027, 5, 1), now, now);
        var open = application with { Id = Guid.NewGuid(), Status = GrantStatus.Open };
        var consumed = application with { Id = Guid.NewGuid(), Status = GrantStatus.Consumed };
        var program = new ProgramInfo(programId, "Program", null, ProgramKind.PerGrantAmount,
            null, null, 62900001, true, new LocalDate(2027, 5, 1), ProgramStatus.Open, [], [application, open, consumed]);

        var html = await RenderAsync("Program", new AdminProgramViewModel
        {
            Program = program,
            Today = new LocalDate(2027, 3, 1),
            CanAdminister = false,
            CanManage = canManage,
        }, Substitute.For<IUserService>());

        var rows = Regex.Matches(html, "<tr\\b[^>]*data-href=\"#(?<id>[^\"]+)\"[^>]*>.*?</tr>", RegexOptions.Singleline | RegexOptions.NonBacktracking);
        rows.Select(r => r.Groups["id"].Value).Should().Equal($"grant-{application.Id}", $"grant-{open.Id}", $"grant-{consumed.Id}");
        rows.Should().NotContain(r => r.Value.Contains("<form", StringComparison.Ordinal));
        Regex.Count(html, "class=\"modal-footer", RegexOptions.NonBacktracking).Should().Be(canManage ? 5 : 0);
        html.Split("class=\"modal fade record-dialog\"").Select(part => Regex.Count(part, "<form\\b", RegexOptions.NonBacktracking))
            .Should().Equal(canManage ? [0, 1, 2, 2, 0] : [0, 0, 0, 0]);
    }

    [HumansTheory]
    [Xunit.InlineData("Form", true)]
    [Xunit.InlineData("Program", true)]
    [Xunit.InlineData("Program", false)]
    public async Task Labels_EachPage_NameTheirField(string view, bool isFixed)
    {
        using var culture = new CultureScope("en");
        var program = new ProgramInfo(Guid.NewGuid(), "Program", null, isFixed ? ProgramKind.FixedPerPerson : ProgramKind.PerGrantAmount,
            isFixed ? 20m : null, null, 62900001, false, new LocalDate(2027, 5, 1), ProgramStatus.Open, [], []);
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

    [HumansTheory]
    [Xunit.InlineData(true)]
    [Xunit.InlineData(false)]
    public async Task Program_Account_LinksOnlyForFinanceReaders(bool canReadFinance)
    {
        using var culture = new CultureScope("en");
        var program = new ProgramInfo(Guid.NewGuid(), "Program", null, ProgramKind.FixedPerPerson,
            20m, null, 62900001, false, new LocalDate(2027, 5, 1), ProgramStatus.Open, [], []);

        var html = await RenderAsync("Program",
            new AdminProgramViewModel { Program = program, Today = new LocalDate(2027, 3, 1), CanAdminister = false, CanManage = true },
            Substitute.For<IUserService>(), canReadFinance: canReadFinance);

        html.Should().Contain("62900001");
        html.Contains(">62900001</a>", StringComparison.Ordinal).Should().Be(canReadFinance);
    }

    private static async Task<string> RenderAsync(string page, object model, IUserService users, string controller = "PreapprovalsAdmin",
        bool canReadFinance = true)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(ProgramViewTests).Assembly.GetName().Name,
            EnvironmentName = "Testing",
        });
        builder.Services.AddLocalization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddControllersWithViews()
            .AddApplicationPart(typeof(PreapprovalsResource).Assembly)
            .AddApplicationPart(typeof(HumanViewComponent).Assembly);
        builder.Services.AddAuthorization(o => o.AddPolicy(FinancePolicies.Read, p => p.RequireAssertion(_ => canReadFinance)));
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
            .GetView(null, $"/Views/{controller}/{page}.cshtml", isMainPage: false);
        result.Success.Should().BeTrue();
        var http = new DefaultHttpContext { RequestServices = services };
        var route = new RouteData();
        route.Values["controller"] = controller;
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
