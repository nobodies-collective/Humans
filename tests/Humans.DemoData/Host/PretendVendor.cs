using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Primitives;
using NodaTime;
using NodaTime.Serialization.SystemTextJson;

namespace Humans.DemoData.Host;

/// <summary>One request as a vendor reads it. <paramref name="Path"/> is cut at the slashes.</summary>
internal sealed record VendorCall(string Method, string[] Path, IReadOnlyDictionary<string, StringValues> Query, JsonNode? Body, HttpRequestMessage Request)
{
    public string? this[string name] => Query.TryGetValue(name, out var value) ? value.ToString() : null;
}

/// <summary>How every vendor's books are saved.</summary>
file static class SavedBooks
{
    internal static readonly JsonSerializerOptions Json = new JsonSerializerOptions().ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);
}

/// <summary>
/// A company the app calls over the internet, played by the demo. The section's own client, sync and checks all run;
/// only the wire is cut. Its books live in the demo's folder, so a demo that is opened again tomorrow still agrees with
/// the app. A call it doesn't know stops the story: it never makes an answer up.
/// </summary>
internal abstract class PretendVendor<TBooks> : IPretendVendor
    where TBooks : class, new()
{
    private readonly string _file;
    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly TBooks _books;

    protected PretendVendor(string name, IHostEnvironment files)
    {
        Name = name;
        _file = Path.Combine(files.ContentRootPath, $"{name}.json");
        _books = File.Exists(_file) ? JsonSerializer.Deserialize<TBooks>(File.ReadAllText(_file), SavedBooks.Json)! : new TBooks();
    }

    public string? NotUnderstood { get; private set; }

    /// <summary>Happens once, while the app waits for its next answer.</summary>
    public Func<Task>? Meanwhile { get; set; }

    protected string Name { get; }

    public HttpMessageHandler NewLine() => new Line(this);

    public Task<T> ReadAsync<T>(Func<TBooks, T> read) => InTurnAsync(books => Task.FromResult(read(books)), writes: false);

    public Task<T> WriteAsync<T>(Func<TBooks, T> act) => InTurnAsync(books => Task.FromResult(act(books)), writes: true);

    public Task WriteAsync(Action<TBooks> act) => WriteAsync(books =>
    {
        act(books);
        return true;
    });

    /// <summary>Null for a call it doesn't know.</summary>
    protected abstract Task<HttpResponseMessage?> AnswerAsync(TBooks books, VendorCall call);

    /// <summary>Written out at once: the books may change before the app reads it.</summary>
    protected static HttpResponseMessage Ok(object body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(body, JsonSerializerOptions.Web), Encoding.UTF8, "application/json"),
    };

    protected static HttpResponseMessage Refuse(HttpStatusCode status, string message) =>
        new(status) { Content = JsonContent.Create(new { status = (int)status, message }) };

    private async Task<HttpResponseMessage> TakeAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = request.Content?.Headers.ContentType?.MediaType is "application/json"
            ? JsonNode.Parse(await request.Content.ReadAsStringAsync(ct))
            : null;
        var url = request.RequestUri!;
        var call = new VendorCall(request.Method.Method, [.. url.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString)],
            QueryHelpers.ParseQuery(url.Query), body, request);
        if (Meanwhile is { } meanwhile)
        {
            Meanwhile = null;
            await meanwhile();
        }

        try
        {
            var answer = await InTurnAsync(books => AnswerAsync(books, call), writes: request.Method != HttpMethod.Get)
                ?? throw new NotSupportedException("it doesn't know that call.");
            answer.RequestMessage = request;
            return answer;
        }
        catch (Exception ex)
        {
            // The app survives most vendor errors, so the story is told as well.
            NotUnderstood = $"The demo's {Name} could not answer {request.Method} {url.PathAndQuery}: {ex.Message}";
            throw new NotSupportedException(NotUnderstood, ex);
        }
    }

    /// <summary>One at a time, and written down before it counts.</summary>
    private async Task<T> InTurnAsync<T>(Func<TBooks, Task<T>> act, bool writes)
    {
        await _turn.WaitAsync();
        try
        {
            var answer = await act(_books);
            if (writes)
                await DemoFiles.WriteAsync(_file, JsonSerializer.Serialize(_books, SavedBooks.Json));
            return answer;
        }
        finally
        {
            _turn.Release();
        }
    }

    /// <summary>The app throws its handlers away every two minutes, and the vendor has to outlive them.</summary>
    private sealed class Line(PretendVendor<TBooks> vendor) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            vendor.TakeAsync(request, cancellationToken);
    }
}

internal interface IPretendVendor
{
    /// <summary>The last thing it had no answer for.</summary>
    string? NotUnderstood { get; }
}
