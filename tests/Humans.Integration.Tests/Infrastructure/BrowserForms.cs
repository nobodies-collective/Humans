using System.Text.RegularExpressions;

namespace Humans.Integration.Tests.Infrastructure;

/// <summary>Submits a form the way a browser does: open the page, then post with the antiforgery token it carried.</summary>
public static partial class BrowserForms
{
    public static async Task<HttpResponseMessage> PostFormAsync(
        this HttpClient client, string pageUrl, string postUrl, params (string Name, string Value)[] fields)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(fields);

        using var page = await client.GetAsync(pageUrl);
        var token = AntiforgeryField().Match(await page.Content.ReadAsStringAsync());
        if (!token.Success)
            throw new InvalidOperationException($"{pageUrl} answered {(int)page.StatusCode} without an antiforgery token.");

        using var form = new FormUrlEncodedContent(fields
            .Select(f => new KeyValuePair<string, string>(f.Name, f.Value))
            .Append(new("__RequestVerificationToken", token.Groups["token"].Value)));
        return await client.PostAsync(postUrl, form);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]{0,200}value=\"(?<token>[^\"]+)\"",
        RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture, 2000)]
    private static partial Regex AntiforgeryField();
}
