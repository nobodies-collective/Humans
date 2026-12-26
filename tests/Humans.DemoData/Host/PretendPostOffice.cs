using System.Collections.Concurrent;
using Humans.Email.Services;

namespace Humans.DemoData.Host;

/// <summary>
/// Takes every mail and brings none. A scene can make it refuse an address, and can read the last mail to somebody, as
/// that person would before clicking the link in it.
/// </summary>
internal sealed class PretendPostOffice : IEmailTransport
{
    private readonly ConcurrentDictionary<string, string> _refused = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Letter> _lastTo = new(StringComparer.OrdinalIgnoreCase);

    public void Refuse(string address, string reason) => _refused[address] = reason;

    public Letter? LastTo(string address) => _lastTo.GetValueOrDefault(address);

    public Task SendAsync(string recipientEmail, string? recipientName, string subject, string htmlBody, string? plainTextBody,
        string? replyTo = null, IDictionary<string, string>? extraHeaders = null, CancellationToken cancellationToken = default,
        bool redact = false, string? templateName = null)
    {
        if (_refused.TryGetValue(recipientEmail, out var reason))
            throw new InvalidOperationException(reason);
        _lastTo[recipientEmail] = new Letter(subject, htmlBody, extraHeaders?.AsReadOnly());
        return Task.CompletedTask;
    }
}

internal sealed record Letter(string Subject, string Html, IReadOnlyDictionary<string, string>? Headers);
