using System.Text.Encodings.Web;
using Humans.Base.Enums;
using Humans.Base.Extensions;
using Humans.Base.Models;
using Humans.Base.Models.Tables;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Localization;

namespace Humans.Base.TagHelpers;

/// <summary>
/// Edits an <see cref="OpenWindow"/> inside an admin form: what it opens and its state now, the page's own date
/// fields, then the override. The form and its save button stay the page's.
///
/// Usage:
///   <open-window label="Submissions" state="@Model.State" name="Override" value="@Model.Override">
///       ...date fields...
///   </open-window>
/// </summary>
[HtmlTargetElement("open-window", Attributes = "label,name")]
public class OpenWindowTagHelper(IStringLocalizer<SharedResource> localizer) : TagHelper
{
    /// <summary>What opens and closes, as plain text.</summary>
    [HtmlAttributeName("label")]
    public string Label { get; set; } = string.Empty;

    /// <summary>Usually an <see cref="OpenState"/>; a section with more stages passes its own enum. Null: no badge.</summary>
    [HtmlAttributeName("state")]
    public Enum? State { get; set; }

    /// <summary>Badge text for an enum with no <c>SharedResource</c> name.</summary>
    [HtmlAttributeName("state-text")]
    public string? StateText { get; set; }

    /// <summary>Posted field name; binds to <c>bool?</c>, empty meaning the dates decide.</summary>
    [HtmlAttributeName("name")]
    public string Name { get; set; } = string.Empty;

    [HtmlAttributeName("value")]
    public bool? Value { get; set; }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var fields = (await output.GetChildContentAsync()).GetContent();
        var enc = HtmlEncoder.Default;
        var badge = State is null
            ? ""
            : $"""<span class="badge {EnumBadgeMap.For(State)}">{enc.Encode(string.IsNullOrEmpty(StateText) ? localizer.EnumDisplay(State) : StateText)}</span>""";

        output.TagName = "fieldset";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", "mb-4");
        output.Content.SetHtmlContent(
            $"""
             <legend class="h6 d-flex align-items-center gap-2 mb-3">{enc.Encode(Label)}{badge}</legend>
             {fields}
             <div>
             {Choice("dates", "", "Follow dates", Value is null)}
             {Choice("open", "true", "Force open", Value is true)}
             {Choice("closed", "false", "Force closed", Value is false)}
             </div>
             """);

        string Choice(string key, string posted, string text, bool chosen)
        {
            var id = enc.Encode($"{Name}-{key}");
            return $"""
                    <div class="form-check form-check-inline">
                    <input class="form-check-input" type="radio" name="{enc.Encode(Name)}" id="{id}" value="{posted}"{(chosen ? " checked" : "")} />
                    <label class="form-check-label" for="{id}">{text}</label>
                    </div>
                    """;
        }
    }
}
