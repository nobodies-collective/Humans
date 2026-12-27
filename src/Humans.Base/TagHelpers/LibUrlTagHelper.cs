using Humans.Base.Helpers;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace Humans.Base.TagHelpers;

/// <summary>Adds the version from <see cref="FrontEndLibraries"/> to a <c>~/lib/&lt;name&gt;/…</c> stylesheet or script.</summary>
[HtmlTargetElement("link", Attributes = "[href^='~/lib/']", TagStructure = TagStructure.WithoutEndTag)]
[HtmlTargetElement("script", Attributes = "[src^='~/lib/']")]
public class LibUrlTagHelper : TagHelper
{
    /// <summary>Before the framework's <c>UrlResolutionTagHelper</c> (-1999), which replaces the <c>~</c>.</summary>
    public override int Order => -2000;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var attribute = string.Equals(output.TagName, "link", StringComparison.OrdinalIgnoreCase) ? "href" : "src";
        output.Attributes.SetAttribute(attribute, FrontEndLibraries.Url(output.Attributes[attribute].Value.ToString()!));
    }
}
