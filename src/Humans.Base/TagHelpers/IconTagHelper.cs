using Microsoft.AspNetCore.Razor.TagHelpers;

namespace Humans.Base.TagHelpers;

/// <summary>
/// Hides a decorative Font Awesome icon from screen readers, which otherwise announce its glyph.
/// </summary>
/// <remarks>
/// An icon that says what it is (<c>aria-label</c>, <c>aria-labelledby</c>, <c>title</c>, <c>role="img"</c>) or sets
/// <c>aria-hidden</c> itself is left alone. Icons a script or C# string writes never pass through here: those carry
/// <c>aria-hidden="true"</c> in their own markup.
/// </remarks>
[HtmlTargetElement("i", Attributes = "class")]
public class IconTagHelper : TagHelper
{
    private static readonly string[] SaysWhatItIs = ["aria-hidden", "aria-label", "aria-labelledby", "title"];

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var classes = output.Attributes["class"]?.Value?.ToString() ?? "";
        if (!classes.Split(' ').Any(c => c.StartsWith("fa-", StringComparison.Ordinal) || c is "fa" or "fas" or "far" or "fab"))
            return;

        if (SaysWhatItIs.Any(output.Attributes.ContainsName)
            || string.Equals(output.Attributes["role"]?.Value?.ToString(), "img", StringComparison.OrdinalIgnoreCase))
            return;

        output.Attributes.SetAttribute("aria-hidden", "true");
    }
}
