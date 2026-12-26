using AwesomeAssertions;
using AngleSharp.Html.Parser;
using Humans.Base.Models;
using Humans.Base.ViewComponents;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;

namespace Humans.Base.Tests.ViewComponents;

public class HumanSearchViewComponentTests
{
    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Prefill_Resolved_UsesIdentity(bool archivedId)
    {
        var userId = Guid.NewGuid();
        var requestedId = archivedId ? Guid.NewGuid() : userId;
        var users = Substitute.For<IUserService>();
        var info = UserInfo.Create(
            new User { Id = userId, BurnerName = "Member", State = UserState.Active }, [], [],
            UserFixtures.Profile());
        users.GetUserInfoAsync(requestedId, Arg.Any<CancellationToken>()).Returns(info);
        var component = new HumanSearchViewComponent(users)
        {
            ViewComponentContext = new ViewComponentContext
            {
                ViewContext = new ViewContext { HttpContext = new DefaultHttpContext() },
            },
        };

        var result = (ViewViewComponentResult)await component.InvokeAsync(selectedUserId: requestedId);

        var model = (HumanSearchPickerViewModel)result.ViewData!.Model!;
        model.SelectedUserId.Should().Be(userId);
        model.SelectedBurnerName.Should().Be("Member");
    }

    [HumansTheory]
    [InlineData("First account", null)]
    [InlineData(null, "Name or email")]
    public async Task SearchBox_Label_NamesTheInput(string? label, string? readOutInstead)
    {
        var html = await RenderAsync(new HumanSearchPickerViewModel { InstanceKey = "a", Label = label, Placeholder = "Name or email" });

        // An aria-label beats a <label> for screen readers, so a labelled box must not have one.
        var page = await new HtmlParser().ParseDocumentAsync(html);
        var input = page.QuerySelector("input[role=combobox]")!;
        input.GetAttribute("aria-label").Should().Be(readOutInstead);
        page.QuerySelector($"label[for='{input.Id}']")?.TextContent.Should().Be(label);
        page.QuerySelectorAll("label").Should().HaveCount(label is null ? 0 : 1);
    }

    private static async Task<string> RenderAsync(HumanSearchPickerViewModel model)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(HumanSearchViewComponentTests).Assembly.GetName().Name,
            EnvironmentName = "Testing",
        });
        builder.Services.AddLocalization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(HumanSearchViewComponent).Assembly);
        await using var app = builder.Build();
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var view = services.GetRequiredService<IRazorViewEngine>()
            .GetView(null, "/Views/Shared/Components/HumanSearch/Default.cshtml", isMainPage: false).View!;
        var http = new DefaultHttpContext { RequestServices = services };
        var action = new ActionContext(http, new RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
        var data = new ViewDataDictionary<HumanSearchPickerViewModel>(
            services.GetRequiredService<IModelMetadataProvider>(), new ModelStateDictionary())
        {
            Model = model,
        };
        using var writer = new StringWriter();
        await view.RenderAsync(new ViewContext(action, view, data,
            new TempDataDictionary(http, Substitute.For<ITempDataProvider>()), writer, new HtmlHelperOptions()));
        return writer.ToString();
    }
}
