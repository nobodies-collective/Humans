using AwesomeAssertions;
using Humans.Base.Enums;
using Humans.Base.TagHelpers;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Xunit;

namespace Humans.Base.Tests.TagHelpers;

public sealed class OpenWindowTagHelperTests : IDisposable
{
    private readonly ServiceProvider _services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();

    public void Dispose() => _services.Dispose();

    [HumansTheory]
    [InlineData(null, "dates")]
    [InlineData(true, "open")]
    [InlineData(false, "closed")]
    public async Task Process_Value_ChecksOneChoice(bool? value, string expected)
    {
        var html = await RenderAsync(value, OpenState.Open);

        html.Split("<input ")[1..].Where(i => i.Contains(" checked", StringComparison.Ordinal))
            .Should().ContainSingle().Which.Should().Contain($"id=\"Forced-{expected}\"");
    }

    [HumansFact]
    public async Task Process_Label_IsEncodedAboveTheDates()
    {
        var html = await RenderAsync(null, OpenState.Closed);

        html.Should().Contain("&lt;b&gt;Guide").And.Contain("badge bg-secondary").And.Contain("DATES");
    }

    // Razor passes a null expression in a string attribute as "".
    [HumansTheory]
    [InlineData("", ">Open</span>")]
    [InlineData("Adjustments only", ">Adjustments only</span>")]
    public async Task Process_StateText_FallsBackToEnumName(string stateText, string expected) =>
        (await RenderAsync(null, OpenState.Open, stateText)).Should().Contain(expected);

    [HumansFact]
    public async Task Process_NoState_HasNoBadge() =>
        (await RenderAsync(null, null)).Should().NotContain("badge");

    private async Task<string> RenderAsync(bool? value, OpenState? state, string? stateText = null)
    {
        var output = new TagHelperOutput("open-window", [],
            (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent().SetHtmlContent("DATES")));
        await new OpenWindowTagHelper(_services.GetRequiredService<IStringLocalizer<SharedResource>>())
        {
            Label = "<b>Guide",
            Name = "Forced",
            Value = value,
            State = state,
            StateText = stateText,
        }.ProcessAsync(new TagHelperContext([], new Dictionary<object, object>(), "id"), output);
        return output.Content.GetContent();
    }
}
