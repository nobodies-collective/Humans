using Serilog.Core;
using Serilog.Events;

namespace Humans.Base.Logging;

/// <summary>
/// Serilog enricher that hides credentials in log event properties: passwords, secrets and calendar feed tokens.
/// Personal data stays readable on purpose, in the server console too: finding a problem in production needs it, and
/// whoever reads the logs, as Board, Admin or on the server, can already see that data in the system.
/// </summary>
public sealed class SecretRedactionEnricher : ILogEventEnricher
{
    private const string ICalFeedPathPrefix = "/api/ical/";

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        var redacted = new List<(string Key, string Text)>();

        foreach (var property in logEvent.Properties)
        {
            if (IsSecret(property.Key))
            {
                redacted.Add((property.Key, "***"));
            }
            else if (IsRequestPathProperty(property.Key) &&
                     property.Value is ScalarValue { Value: string path } &&
                     ScrubICalFeedToken(path) is { } scrubbed)
            {
                redacted.Add((property.Key, scrubbed));
            }
        }

        foreach (var (key, text) in redacted)
        {
            logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(key, text));
        }
    }

    private static bool IsSecret(string propertyName) =>
        propertyName.Contains("password", StringComparison.OrdinalIgnoreCase) ||
        propertyName.Contains("secret", StringComparison.OrdinalIgnoreCase);

    private static bool IsRequestPathProperty(string propertyName)
    {
        return propertyName.Equals("RequestPath", StringComparison.OrdinalIgnoreCase) ||
               propertyName.Equals("Path", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The iCal feed URL carries the user's feed token as a path segment
    /// (<c>/api/ical/{userId}/{token}.ics</c>). Keep the userId (IDs stay
    /// intact for debugging) but redact the token so request logs aren't a
    /// credential store. Returns null when the path isn't an iCal feed path.
    /// </summary>
    private static string? ScrubICalFeedToken(string path)
    {
        if (!path.StartsWith(ICalFeedPathPrefix, StringComparison.OrdinalIgnoreCase))
            return null;

        var userIdEnd = path.IndexOf('/', ICalFeedPathPrefix.Length);
        if (userIdEnd < 0)
            return null; // no token segment present — nothing to scrub

        return $"{path[..userIdEnd]}/[redacted].ics";
    }
}
