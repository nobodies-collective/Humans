using System.Net;
using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Io;

namespace Humans.DemoData.Telling;

/// <summary>
/// One signed-in person using the app's own pages: it opens a page, fills the form it finds there and sends it. A page
/// or form that no longer works stops the demo with the message the person would have read.
/// </summary>
internal sealed class Browser(HttpClient client, string who) : IDisposable
{
    private readonly IBrowsingContext _pages = BrowsingContext.New(Configuration.Default);

    public async Task<IHtmlDocument> OpenAsync(string url)
    {
        for (var hops = 0; hops < 5; hops++)
        {
            using var response = await client.GetAsync(url);
            if (response.Headers.Location is { } next)
            {
                url = next.IsAbsoluteUri ? next.PathAndQuery : next.ToString();
                continue;
            }

            var html = await response.Content.ReadAsStringAsync();
            if (response.StatusCode != HttpStatusCode.OK)
                throw new InvalidOperationException($"{who} opened {url} and got {(int)response.StatusCode}.");
            return await ReadAsync(url, html);
        }

        throw new InvalidOperationException($"{who} was sent around in circles from {url}.");
    }

    /// <summary>
    /// Opens <paramref name="url"/>, fills the one form the CSS selector <paramref name="form"/> matches, and sends it.
    /// A name in <paramref name="values"/> the form doesn't have is added, as a page's script would. Returns the page
    /// the person ends up on.
    /// </summary>
    public async Task<IHtmlDocument> SubmitAsync(string url, string form, params (string Name, string Value)[] values)
    {
        var (response, target) = await SendAsync(url, form, values);
        using var _ = response;
        var answer = response.Headers.Location is { } next
            ? await OpenAsync(next.IsAbsoluteUri ? next.PathAndQuery : next.ToString())
            : await ReadAsync(target, await response.Content.ReadAsStringAsync());
        if (response.Headers.Location is null && response.StatusCode != HttpStatusCode.OK)
            throw new InvalidOperationException($"{who} sent {target} and got {(int)response.StatusCode}.");

        // Marked alerts answer what was just sent; other red ones belong to the page.
        var refusal = answer.QuerySelectorAll("[data-temp-data-alert].alert-danger, .validation-summary-errors, .field-validation-error")
            .Select(e => e.TextContent.Trim()).FirstOrDefault(text => text.Length > 0);
        return refusal is null ? answer : throw new InvalidOperationException($"{who} sent {target} and was refused: {refusal}");
    }

    /// <summary>For a form that sends the person on to another site. Returns the address there.</summary>
    public async Task<Uri> LeaveAsync(string url, string form, params (string Name, string Value)[] values)
    {
        var (response, target) = await SendAsync(url, form, values);
        using var _ = response;
        return response.Headers.Location is { IsAbsoluteUri: true } away
            ? away
            : throw new InvalidOperationException($"{who} sent {target}, got {(int)response.StatusCode} and stayed.");
    }

    /// <summary>What a program sends on its own, without a page.</summary>
    public async Task PostAsync(string url, params (string Name, string Value)[] values)
    {
        using var content = new FormUrlEncodedContent(values.Select(v => KeyValuePair.Create(v.Name, v.Value)));
        using var response = await client.PostAsync(url, content);
        if (response.StatusCode != HttpStatusCode.OK)
            throw new InvalidOperationException($"{who} sent {url} and got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }

    public void Dispose()
    {
        _pages.Dispose();
        client.Dispose();
    }

    private async Task<(HttpResponseMessage Response, string Target)> SendAsync(string url, string form, (string Name, string Value)[] values)
    {
        var page = await OpenAsync(url);
        if (page.QuerySelectorAll(form) is not [IHtmlFormElement found])
            throw new InvalidOperationException($"{who} looked for one form {form} on {url} and found {page.QuerySelectorAll(form).Length}.");

        foreach (var (name, value) in values)
            Fill(found, name, value);

        var submission = found.GetSubmission()
            ?? throw new InvalidOperationException($"The form {form} on {url} can't be sent.");
        using var content = new StreamContent(submission.Body);
        content.Headers.TryAddWithoutValidation(HeaderNames.ContentType, submission.MimeType);
        var target = found.GetAttribute(AttributeNames.Action) is { Length: > 0 } action ? action : url;
        return (await client.PostAsync(target, content), target);
    }

    /// <summary>A page without an address has no forms that can be sent.</summary>
    private async Task<IHtmlDocument> ReadAsync(string url, string html) =>
        (IHtmlDocument)await _pages.OpenAsync(page => page.Content(html).Address(new Uri(client.BaseAddress!, url)));

    private static void Fill(IHtmlFormElement form, string name, string value)
    {
        var fields = form.Elements.Where(e => string.Equals(e.GetAttribute(AttributeNames.Name), name, StringComparison.Ordinal)).ToList();
        switch (fields.FirstOrDefault())
        {
            // A list of boxes under one name: tick the one with this value.
            case IHtmlInputElement { Type: "checkbox" } when fields.Count(f => f is IHtmlInputElement { Type: "checkbox" }) > 1:
                var one = fields.OfType<IHtmlInputElement>().FirstOrDefault(b => string.Equals(b.Value, value, StringComparison.Ordinal));
                (one ?? throw new InvalidOperationException($"The boxes {name} have no choice {value}.")).IsChecked = true;
                break;
            case IHtmlInputElement { Type: "checkbox" } box:
                box.IsChecked = string.Equals(value, "true", StringComparison.Ordinal);
                break;
            case IHtmlInputElement { Type: "radio" }:
                foreach (var radio in fields.OfType<IHtmlInputElement>())
                    radio.IsChecked = string.Equals(radio.Value, value, StringComparison.Ordinal);
                break;
            case IHtmlInputElement input:
                input.Value = value;
                break;
            case IHtmlTextAreaElement text:
                text.Value = value;
                break;
            case IHtmlSelectElement select:
                if (select.Options.All(o => !string.Equals(o.Value, value, StringComparison.Ordinal)))
                    throw new InvalidOperationException($"The list {name} has no choice {value}.");
                select.Value = value;
                break;
            default:
                var added = (IHtmlInputElement)form.Owner!.CreateElement("input");
                added.Type = "hidden";
                added.Name = name;
                added.Value = value;
                form.AppendChild(added);
                break;
        }
    }
}
