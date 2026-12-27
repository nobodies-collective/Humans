using System.Text.RegularExpressions;
using AwesomeAssertions;
using Humans.Base.Models;
using Humans.Base.TagHelpers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Humans.Base.Tests.TagHelpers;

public class IconTagHelperTests
{
    private static TagHelperOutput Run(string cssClass, params TagHelperAttribute[] attributes)
    {
        // Razor hands a dynamic class over as an IHtmlContent, not a string.
        var output = new TagHelperOutput("i", new TagHelperAttributeList([new("class", new HtmlString(cssClass)), .. attributes]),
            (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        new IconTagHelper().Process(new TagHelperContext([], new Dictionary<object, object>(), "id"), output);
        return output;
    }

    [HumansTheory]
    [Xunit.InlineData("fa-solid fa-car me-2")]
    [Xunit.InlineData("me-1 fa-brands fa-google")]
    [Xunit.InlineData("fa fa-history")]
    public void Process_DecorativeIcon_IsHidden(string cssClass) =>
        Run(cssClass).Attributes["aria-hidden"].Value.Should().Be("true");

    [HumansTheory]
    [Xunit.InlineData("aria-label", "Allowed")]
    [Xunit.InlineData("aria-labelledby", "heading")]
    [Xunit.InlineData("title", "Warmed")]
    [Xunit.InlineData("role", "img")]
    public void Process_IconSaysWhatItIs_StaysVisible(string attribute, string value) =>
        Run("fa-solid fa-check", new TagHelperAttribute(attribute, value)).Attributes.ContainsName("aria-hidden").Should().BeFalse();

    [HumansFact]
    public void Process_ExplicitAriaHidden_IsKept() =>
        Run("fa-solid fa-check", new TagHelperAttribute("aria-hidden", "false")).Attributes["aria-hidden"].Value.Should().Be("false");

    [HumansTheory]
    [Xunit.InlineData("text-muted")]
    [Xunit.InlineData("fabulous")]
    public void Process_ItalicText_IsLeftAlone(string cssClass) =>
        Run(cssClass).Attributes.ContainsName("aria-hidden").Should().BeFalse();

    [HumansFact]
    public async Task RenderedView_EachIcon_IsHiddenOrLabelled()
    {
        var html = await RenderAccessMatrixAsync();

        var icons = Regex.Matches(html, "<i [^>]*>", RegexOptions.None, TimeSpan.FromSeconds(1)).Select(m => m.Value).ToList();
        icons.Should().Contain("""<i class="fa-solid fa-circle-info" aria-hidden="true">""");
        icons.Should().Contain("""<i class="fa-solid fa-circle-check text-success" role="img" aria-label="Allowed">""");
        icons.Should().OnlyContain(i => i.Contains("aria-hidden=\"true\"") ^ i.Contains("aria-label="));
    }

    private static async Task<string> RenderAccessMatrixAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(IconTagHelperTests).Assembly.GetName().Name,
            EnvironmentName = "Testing",
        });
        builder.Services.AddLocalization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddControllersWithViews()
            .AddApplicationPart(typeof(IconTagHelper).Assembly)
            .AddViewLocalization();
        await using var app = builder.Build();
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var view = services.GetRequiredService<IRazorViewEngine>()
            .GetView(null, "/Views/Shared/Components/AccessMatrix/Default.cshtml", isMainPage: false).View!;
        var http = new DefaultHttpContext { RequestServices = services };
        var data = new ViewDataDictionary(services.GetRequiredService<IModelMetadataProvider>(), new ModelStateDictionary())
        {
            Model = new SectionHelpViewModel
            {
                SectionKey = "Teams",
                SectionName = "Teams",
                AccessMatrix = new AccessMatrixData
                {
                    Key = "Teams",
                    SectionName = "Teams",
                    Order = 10,
                    Roles = ["Volunteer", "Board"],
                    Features = [AccessMatrixFeature.Of("Do a thing", ("Volunteer", AccessLevel.Allowed))],
                },
            },
        };
        using var writer = new StringWriter();
        await view.RenderAsync(new ViewContext(
            new ActionContext(http, new RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor()),
            view, data, new TempDataDictionary(http, Substitute.For<ITempDataProvider>()), writer, new HtmlHelperOptions()));
        return writer.ToString();
    }
}
