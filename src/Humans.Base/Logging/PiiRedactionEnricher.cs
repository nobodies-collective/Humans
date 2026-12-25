using System.Globalization;
using System.Text.RegularExpressions;
using Serilog.Core;
using Serilog.Events;
using Humans.Base.Extensions;

namespace Humans.Base.Logging;

/// <summary>
/// Serilog enricher that redacts PII values from log event properties.
/// Property names are matched case-insensitively. IDs/GUIDs are left intact for debugging.
/// An email address is masked in every property, whatever its name, except the ones that hold a group's address.
/// Retained prefixes stay within two UTF-16 units without splitting surrogate pairs.
/// </summary>
public sealed partial class PiiRedactionEnricher : ILogEventEnricher
{
    private static readonly HashSet<string> ExactPiiProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        "Email",
        "EmailAddress",
        "UserEmail",
        "UserName",
        "Name",
        "Phone",
        "PhoneNumber",
        "IpAddress",
        "RemoteIp",
        "To",
        "Recipient",
    };

    /// <summary>A team's group address isn't a person, and the Google sync logs are unreadable without it.</summary>
    private static readonly HashSet<string> GroupAddressProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        "GroupEmail",
        "GroupKey",
    };

    private const string ICalFeedPathPrefix = "/api/ical/";

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        var keysToRedact = new List<string>();
        var pathsToScrub = new List<(string Key, string Scrubbed)>();
        var addressesToMask = new List<LogEventProperty>();

        foreach (var property in logEvent.Properties)
        {
            if (ShouldRedact(property.Key))
            {
                keysToRedact.Add(property.Key);
            }
            else if (IsRequestPathProperty(property.Key) &&
                     property.Value is ScalarValue { Value: string path } &&
                     ScrubICalFeedToken(path) is { } scrubbed)
            {
                pathsToScrub.Add((property.Key, scrubbed));
            }
            else if (!GroupAddressProperties.Contains(property.Key) &&
                     MaskAddresses(property.Value) is var masked &&
                     !ReferenceEquals(masked, property.Value))
            {
                addressesToMask.Add(new LogEventProperty(property.Key, masked));
            }
        }

        foreach (var key in keysToRedact)
        {
            var original = logEvent.Properties[key];
            var redacted = RedactValue(key, original);
            logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(key, redacted));
        }

        foreach (var (key, scrubbed) in pathsToScrub)
        {
            logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(key, scrubbed));
        }

        foreach (var property in addressesToMask)
        {
            logEvent.AddOrUpdateProperty(property);
        }
    }

    private static LogEventPropertyValue MaskAddresses(LogEventPropertyValue value) => value switch
    {
        ScalarValue { Value: string text } => MaskText(value, text),
        ScalarValue { Value: Uri link } => MaskText(value, link.ToString()),
        SequenceValue list => new SequenceValue(list.Elements.Select(MaskAddresses)),
        StructureValue record => new StructureValue(
            record.Properties.Select(p => new LogEventProperty(p.Name, MaskAddresses(p.Value))), record.TypeTag),
        // As text: two addresses can mask to the same key, which a dictionary refuses.
        DictionaryValue map => MaskText(map, map.ToString(null, CultureInfo.InvariantCulture)),
        _ => value,
    };

    private static LogEventPropertyValue MaskText(LogEventPropertyValue value, string text) =>
        MaskAddresses(text) is var masked && string.Equals(masked, text, StringComparison.Ordinal)
            ? value
            : new ScalarValue(masked);

    /// <summary>
    /// Masks every email address inside free text (<c>al***@example.com</c>). For text no enricher sees: a log event's
    /// exception is not a property, so whatever hands one out masks it here first.
    /// </summary>
    public static string MaskAddresses(string text) =>
        EmailAddress().Replace(text, match => MaskAddress(match.Value));

    /// <summary>
    /// Retains up to 2 UTF-16 units + ***, then any +tag and @domain. A hidden tag made plus-address failures read as
    /// plain-address ones.
    /// </summary>
    private static string MaskAddress(string address)
    {
        if (address.Contains("***", StringComparison.Ordinal))
            return address;

        var at = address.IndexOf('@', StringComparison.Ordinal);
        if (at < 0)
            at = address.LastIndexOf("%40", StringComparison.OrdinalIgnoreCase);
        var plus = address.IndexOf('+', 0, at);
        var end = plus > 0 ? plus : at;
        return $"{address.Truncate(Math.Min(2, end))}***{address[end..]}";
    }

    /// <summary>An address anywhere in a text, its @ plain or as a URL writes it.</summary>
    [GeneratedRegex(@"[^\s@<>()\[\]{},;:""'`/\\=|*.][^\s@<>()\[\]{},;:""`/\\=|]*(?:@|%40)(?:[\p{L}\p{N}-]+\.)+\p{L}[\p{L}\p{N}-]*",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex EmailAddress();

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

    private static bool ShouldRedact(string propertyName)
    {
        if (ExactPiiProperties.Contains(propertyName))
            return true;

        return propertyName.Contains("password", StringComparison.OrdinalIgnoreCase) ||
               propertyName.Contains("secret", StringComparison.OrdinalIgnoreCase);
    }


    private static object RedactValue(string propertyName, LogEventPropertyValue original)
    {
        if (original is not ScalarValue scalar || scalar.Value is not string stringValue)
            return "***";

        if (string.IsNullOrEmpty(stringValue))
            return stringValue;

        if (propertyName.Contains("email", StringComparison.OrdinalIgnoreCase) ||
            propertyName.Equals("To", StringComparison.OrdinalIgnoreCase) ||
            propertyName.Equals("Recipient", StringComparison.OrdinalIgnoreCase) ||
            propertyName.Equals("UserEmail", StringComparison.OrdinalIgnoreCase))
        {
            if (stringValue.IndexOf('@', StringComparison.Ordinal) > 0)
                return MaskAddresses(MaskAddress(stringValue));
        }

        // Password/secret: fully redact
        if (propertyName.Contains("password", StringComparison.OrdinalIgnoreCase) ||
            propertyName.Contains("secret", StringComparison.OrdinalIgnoreCase))
        {
            return "***";
        }

        // Other PII (names, phones, IPs): retain up to 2 UTF-16 units + ***
        if (stringValue.Length <= 2)
            return stringValue;

        return $"{stringValue.Truncate(2)}***";
    }
}
