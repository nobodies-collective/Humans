using AwesomeAssertions;
using Humans.Base.Helpers;
using Humans.Base.TagHelpers;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Xunit;

namespace Humans.Base.Tests.TagHelpers;

public class LibUrlTagHelperTests
{
    [HumansTheory]
    [InlineData("link", "href")]
    [InlineData("script", "src")]
    public void Process_LibPath_GetsListedVersion(string tag, string attribute)
    {
        var output = new TagHelperOutput(tag, [new TagHelperAttribute(attribute, new HtmlString("~/lib/bootstrap/css/x.css"))],
            (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

        new LibUrlTagHelper().Process(new TagHelperContext([], new Dictionary<object, object>(), "id"), output);

        output.Attributes[attribute].Value.Should().Be($"~/lib/bootstrap/{FrontEndLibraries.Versions["bootstrap"]}/css/x.css");
    }
}
