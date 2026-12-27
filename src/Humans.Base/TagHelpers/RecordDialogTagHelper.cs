using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Mvc.TagHelpers;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Localization;

namespace Humans.Base.TagHelpers;

/// <summary>
/// The dialog that changes one record of a list, or adds one: title, subtitle and state on top, the page's own fields,
/// then a quiet destructive action at the left, Cancel, and one main button at the right. It knows nothing about the
/// fields. For desktop-only (admin) screens; how it should work on a phone is not decided.
///
/// Usage:
///   <record-dialog id="grant-@g.Id" title="@g.Label">
///       <record-dialog-subtitle>...the person...</record-dialog-subtitle>
///       <record-dialog-badge><status-badge value="@g.Status" /></record-dialog-badge>
///       <form method="post" asp-action="Amount" asp-route-id="@g.Id">
///           ...fields...
///           <record-dialog-footer danger="Revoke…">
///               <button type="submit" class="btn btn-primary">Save amount</button>
///           </record-dialog-footer>
///       </form>
///       <form method="post" asp-action="Revoke" asp-route-id="@g.Id">
///           ...the reason...
///           <record-dialog-footer><button type="submit" class="btn btn-danger">Revoke</button></record-dialog-footer>
///       </form>
///   </record-dialog>
///
/// A second form is a second step: <c>danger</c> opens it, and its Cancel reads Back. With no form, the content is the
/// read-only body, for someone who may not act or a record that is finished. Its address opens it (site.js), so the
/// table takes <c>.RowHref(g => $"#grant-{g.Id}")</c>, one cell links to it for the keyboard, the person's name keeps
/// its own link, and a button that opens it is a link too.
/// </summary>
[HtmlTargetElement("record-dialog", Attributes = "id,title")]
public class RecordDialogTagHelper(IStringLocalizer<SharedResource> localizer) : TagHelper
{
    /// <summary>Unique on the page; also the dialog's address (<c>#id</c>).</summary>
    [HtmlAttributeName("id")]
    public string Id { get; set; } = string.Empty;

    /// <summary>Names the record or the task ("Issue a pre-approval"), as plain text.</summary>
    [HtmlAttributeName("title")]
    public string Title { get; set; } = string.Empty;

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var parts = new Parts(Id);
        context.Items[typeof(Parts)] = parts;
        var content = (await output.GetChildContentAsync()).GetContent();
        var enc = HtmlEncoder.Default;
        var titleId = $"{Id}-title";

        output.TagName = "div";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("id", Id);
        output.Attributes.SetAttribute("class", "modal fade record-dialog");
        output.Attributes.SetAttribute("tabindex", "-1");
        output.Attributes.SetAttribute("aria-labelledby", titleId);
        output.Attributes.SetAttribute("aria-hidden", "true");
        output.Content.SetHtmlContent(
            $"""
             <div class="modal-dialog modal-dialog-centered"><div class="modal-content overflow-hidden">
             <div class="modal-header border-0 px-4 pt-4 pb-0 gap-3 align-items-start">
             <div><h2 class="modal-title h4 mb-2" id="{enc.Encode(titleId)}">{enc.Encode(Title)}</h2>{Wrap("d-inline-flex", parts.Subtitle)}</div>
             {Wrap("d-flex ms-auto mt-1", parts.Badge)}
             <button type="button" class="btn-close m-0 p-1{(parts.Badge is null ? " ms-auto" : "")}" data-bs-dismiss="modal" aria-label="{enc.Encode(localizer["Common_Close"])}"></button>
             </div>
             {(parts.Forms == 0 ? Wrap("modal-body px-4", content) : content)}
             </div></div>
             """);
    }

    private static string Wrap(string css, string? html) => html is null ? "" : $"<div class=\"{css}\">{html}</div>";

    /// <summary>What the nested tag helpers hand to the dialog and its forms while the child content renders.</summary>
    internal sealed class Parts(string dialogId)
    {
        public string DialogId { get; } = dialogId;
        public string? Subtitle { get; set; }
        public string? Badge { get; set; }

        /// <summary>Forms started so far: 1 inside the first.</summary>
        public int Forms { get; set; }

        /// <summary>The footer of the form that is rendering.</summary>
        public string? Footer { get; set; }

        internal static Parts Of(TagHelperContext context) => (Parts)context.Items[typeof(Parts)];

        internal static async Task<string> TakeContentAsync(TagHelperOutput output)
        {
            var html = (await output.GetChildContentAsync()).GetContent().Trim();
            output.SuppressOutput();
            return html;
        }
    }
}

/// <summary>What stands under the title of a <c>&lt;record-dialog&gt;</c>, typically the person. Emits nothing itself.</summary>
[HtmlTargetElement("record-dialog-subtitle", ParentTag = "record-dialog")]
public class RecordDialogSubtitleTagHelper : TagHelper
{
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output) =>
        RecordDialogTagHelper.Parts.Of(context).Subtitle = await RecordDialogTagHelper.Parts.TakeContentAsync(output);
}

/// <summary>The record's state at the right of the title, a <c>&lt;status-badge&gt;</c>. Emits nothing itself.</summary>
[HtmlTargetElement("record-dialog-badge", ParentTag = "record-dialog")]
public class RecordDialogBadgeTagHelper : TagHelper
{
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output) =>
        RecordDialogTagHelper.Parts.Of(context).Badge = await RecordDialogTagHelper.Parts.TakeContentAsync(output);
}

/// <summary>A form directly in a <c>&lt;record-dialog&gt;</c>: one step of it. The first shows, the next is hidden until asked for.</summary>
[HtmlTargetElement("form", ParentTag = "record-dialog")]
public class RecordDialogFormTagHelper : TagHelper
{
    /// <summary>MVC's own form helpers render the content before this one's turn, so the step is counted here.</summary>
    public override void Init(TagHelperContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var parts = RecordDialogTagHelper.Parts.Of(context);
        parts.Forms++;
        parts.Footer = null;
    }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var parts = RecordDialogTagHelper.Parts.Of(context);
        var fields = (await output.GetChildContentAsync()).GetContent();

        output.AddClass("record-dialog-step", HtmlEncoder.Default);
        output.AddClass("collapse", HtmlEncoder.Default);
        if (parts.Forms == 1)
            output.AddClass("show", HtmlEncoder.Default);
        output.Content.SetHtmlContent($"<div class=\"modal-body px-4\">{fields}</div>{parts.Footer}");
    }
}

/// <summary>
/// The buttons of a form in a <c>&lt;record-dialog&gt;</c>. The content is its one main button (<c>btn-primary</c>, or
/// <c>btn-danger</c> on the destructive step); Cancel, or Back on a second step, comes with it.
/// </summary>
[HtmlTargetElement("record-dialog-footer", ParentTag = "form")]
public class RecordDialogFooterTagHelper(IStringLocalizer<SharedResource> localizer) : TagHelper
{
    /// <summary>The destructive action ("Revoke…"), as quiet text at the left; it opens the dialog's other form.</summary>
    [HtmlAttributeName("danger")]
    public string? Danger { get; set; }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var parts = RecordDialogTagHelper.Parts.Of(context);
        var main = await RecordDialogTagHelper.Parts.TakeContentAsync(output);
        var enc = HtmlEncoder.Default;
        var switchForm = $"data-bs-toggle=\"collapse\" data-bs-target=\"#{enc.Encode(parts.DialogId)} .record-dialog-step\"";
        var danger = Danger is null ? "" :
            $"<button type=\"button\" class=\"btn btn-link link-danger text-decoration-none px-0 ms-0 me-auto\" {switchForm}>{enc.Encode(Danger)}</button>";
        var (leave, label) = parts.Forms == 1
            ? ("data-bs-dismiss=\"modal\"", localizer["Common_Cancel"])
            : (switchForm + " data-record-dialog-back", localizer["Common_Back"]);
        parts.Footer =
            $"""
             <div class="modal-footer px-4">
             {danger}
             <button type="button" class="btn btn-link link-secondary text-decoration-none" {leave}>{enc.Encode(label)}</button>
             {main}
             </div>
             """;
    }
}
