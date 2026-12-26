using AwesomeAssertions;
using Humans.Base.TagHelpers;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Humans.Base.Tests.TagHelpers;

public sealed class RecordDialogTagHelperTests : IDisposable
{
    private readonly ServiceProvider _services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
    private readonly Dictionary<object, object> _items = [];

    public void Dispose() => _services.Dispose();

    private IStringLocalizer<SharedResource> Localizer => _services.GetRequiredService<IStringLocalizer<SharedResource>>();

    private async Task<TagHelperOutput> RunAsync(TagHelper helper, params Func<Task<string>>[] children)
    {
        var output = new TagHelperOutput("x", [], async (_, _) =>
        {
            var content = new DefaultTagHelperContent();
            foreach (var child in children)
                content.AppendHtml(await child());
            return content;
        });
        var context = new TagHelperContext([], _items, "id");
        helper.Init(context);
        await helper.ProcessAsync(context, output);
        return output;
    }

    private Func<Task<string>> Slot(TagHelper helper, string html) => async () =>
        (await RunAsync(helper, () => Task.FromResult(html))).Content.GetContent();

    private Func<Task<string>> Form(string fields, string button, string? danger = null) => async () =>
    {
        var form = await RunAsync(new RecordDialogFormTagHelper(), () => Task.FromResult(fields),
            Slot(new RecordDialogFooterTagHelper(Localizer) { Danger = danger }, button));
        return $"<form class=\"{form.Attributes["class"].Value}\">{form.Content.GetContent()}</form>";
    };

    private async Task<string> DialogAsync(params Func<Task<string>>[] children) =>
        (await RunAsync(new RecordDialogTagHelper(Localizer) { Id = "grant-1", Title = "<b>Crew" }, children)).Content.GetContent();

    [HumansFact]
    public async Task Dialog_TwoForms_DangerOpensTheSecond()
    {
        var html = await DialogAsync(
            Form("AMOUNT", "<button>Save</button>", danger: "Revoke <all>"),
            Form("REASON", "<button>Revoke</button>"));

        var forms = html.Split("<form ")[1..];
        forms[0].Should().StartWith("class=\"record-dialog-step collapse show\"><div class=\"modal-body px-4\">AMOUNT</div>");
        forms[1].Should().StartWith("class=\"record-dialog-step collapse\"><div class=\"modal-body px-4\">REASON</div>");

        const string switches = "data-bs-toggle=\"collapse\" data-bs-target=\"#grant-1 .record-dialog-step\"";
        Buttons(forms[0]).Should().SatisfyRespectively(
            danger => danger.Should().Contain(switches).And.Contain("link-danger").And.EndWith(">Revoke &lt;all&gt;"),
            cancel => cancel.Should().Contain("data-bs-dismiss=\"modal\"").And.EndWith(">" + Localizer["Common_Cancel"]),
            save => save.Should().Be(">Save"));
        Buttons(forms[1]).Should().SatisfyRespectively(
            back => back.Should().Contain(switches).And.Contain("data-record-dialog-back").And.EndWith(">" + Localizer["Common_Back"]),
            revoke => revoke.Should().Be(">Revoke"));
    }

    [HumansFact]
    public async Task Dialog_NoForm_ContentIsReadOnly()
    {
        var html = await DialogAsync(
            Slot(new RecordDialogSubtitleTagHelper(), "SUBTITLE"),
            Slot(new RecordDialogBadgeTagHelper(), "BADGE"),
            () => Task.FromResult("FACTS"));

        html.Should().MatchRegex("(?s)&lt;b&gt;Crew</h2>.*SUBTITLE.*BADGE.*<div class=\"modal-body px-4\">FACTS</div>")
            .And.NotContain("modal-footer");
    }

    private static IEnumerable<string> Buttons(string form) =>
        form[form.IndexOf("modal-footer", StringComparison.Ordinal)..].Split("<button")[1..].Select(b => b[..b.IndexOf("</button>", StringComparison.Ordinal)]);
}
