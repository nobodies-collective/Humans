using System.Globalization;
using AwesomeAssertions;
using Humans.Base.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Humans.Base.Tests.Logging;

public class PiiRedactionEnricherTests
{
    private readonly PiiRedactionEnricher _enricher = new();

    [HumansFact]
    public void Enrich_ICalFeedRequestPath_RedactsToken()
    {
        var userId = Guid.NewGuid();
        var token = Guid.NewGuid();
        var logEvent = CreateLogEvent("RequestPath", $"/api/ical/{userId}/{token}.ics");

        _enricher.Enrich(logEvent, new SimplePropertyFactory());

        var value = ((ScalarValue)logEvent.Properties["RequestPath"]).Value;
        value.Should().Be($"/api/ical/{userId}/[redacted].ics");
        value.As<string>().Should().NotContain(token.ToString());
    }

    [HumansFact]
    public void Enrich_ICalFeedPathProperty_RedactsTokenToo()
    {
        var userId = Guid.NewGuid();
        var logEvent = CreateLogEvent("Path", $"/api/ical/{userId}/{Guid.NewGuid()}.ics");

        _enricher.Enrich(logEvent, new SimplePropertyFactory());

        ((ScalarValue)logEvent.Properties["Path"]).Value
            .Should().Be($"/api/ical/{userId}/[redacted].ics");
    }

    [HumansFact]
    public void Enrich_NonICalRequestPath_LeftUntouched()
    {
        var logEvent = CreateLogEvent("RequestPath", "/Shifts/Mine");

        _enricher.Enrich(logEvent, new SimplePropertyFactory());

        ((ScalarValue)logEvent.Properties["RequestPath"]).Value.Should().Be("/Shifts/Mine");
    }

    [HumansFact]
    public void Enrich_NonStringRequestPath_LeftUntouched()
    {
        var logEvent = CreateLogEvent("RequestPath", 42);

        _enricher.Enrich(logEvent, new SimplePropertyFactory());

        ((ScalarValue)logEvent.Properties["RequestPath"]).Value.Should().Be(42);
    }

    [HumansTheory]
    [Xunit.InlineData("Name", "Alice", "Al***")]
    [Xunit.InlineData("Name", "A", "A")]
    [Xunit.InlineData("Name", "x😀", "x***")]
    [Xunit.InlineData("Name", "😀x", "😀***")]
    [Xunit.InlineData("UserName", "x😀", "x***")]
    [Xunit.InlineData("Email", "ab@example.com", "ab***@example.com")]
    [Xunit.InlineData("Email", "happy+1234@peterplant.net", "ha***+1234@peterplant.net")]
    [Xunit.InlineData("Email", "x😀@example.com", "x***@example.com")]
    [Xunit.InlineData("To", "x😀@example.com", "x***@example.com")]
    [Xunit.InlineData("Recipient", "alice@example.com", "al***@example.com")]
    [Xunit.InlineData("recipient", "x😀@example.com", "x***@example.com")]
    [Xunit.InlineData("Email", "😀@example.com", "😀***@example.com")]
    public void Enrich_RetainedPiiPrefix_KeepsUnicode(
        string propertyName, string text, string expected)
    {
        var logEvent = CreateLogEvent(propertyName, text);

        _enricher.Enrich(logEvent, new SimplePropertyFactory());

        ((ScalarValue)logEvent.Properties[propertyName]).Value.Should().Be(expected);
    }

    [HumansTheory]
    [Xunit.InlineData("previousEmail", "alice@example.com", "al***@example.com")]
    [Xunit.InlineData("address", "happy+1234@example.net", "ha***+1234@example.net")]
    [Xunit.InlineData("Error", "Cannot add 'o'brien@example.com' (alice@mail.example.org).", "Cannot add 'o'***@example.com' (al***@mail.example.org).")]
    [Xunit.InlineData("Url", "/api/subscribers/alice%40example.com?limit=1", "/api/subscribers/al***%40example.com?limit=1")]
    [Xunit.InlineData("To", "alice@example.com, bob@example.org", "al***@example.com, bo***@example.org")]
    [Xunit.InlineData("Error", "x***@example.com was refused", "x***@example.com was refused")]
    public void Enrich_AddressInAnyProperty_IsMasked(string propertyName, string text, string expected)
    {
        var logEvent = CreateLogEvent(propertyName, text);

        _enricher.Enrich(logEvent, new SimplePropertyFactory());

        ((ScalarValue)logEvent.Properties[propertyName]).Value.Should().Be(expected);
    }

    [HumansFact]
    public void Enrich_AddressesInsideOtherShapes_AreMasked()
    {
        Log("Skipped {emails}", new[] { "alice@example.com", "bob@example.org" })
            .Should().Be("""Skipped ["al***@example.com", "bo***@example.org"]""");
        Log("Skipped {@Person}", new { Home = "alice@example.com", Age = 40 })
            .Should().Be("""Skipped { Home: "al***@example.com", Age: 40 }""");
        // Both keys mask to the same text.
        Log("Skipped {Roles}", new Dictionary<string, int>(StringComparer.Ordinal) { ["alice@example.com"] = 1, ["alan@example.com"] = 2 })
            .Should().Contain("al***@example.com").And.NotContain("alice").And.NotContain("alan");
        Log("Skipped {Link}", new Uri("mailto:alice@example.com")).Should().Contain("al***@example.com");
    }

    [HumansTheory]
    [Xunit.InlineData("GroupEmail")]
    [Xunit.InlineData("GroupKey")]
    public void Enrich_GroupAddress_StaysReadable(string propertyName)
    {
        var logEvent = CreateLogEvent(propertyName, "kitchen@example.com");

        _enricher.Enrich(logEvent, new SimplePropertyFactory());

        ((ScalarValue)logEvent.Properties[propertyName]).Value.Should().Be("kitchen@example.com");
    }

    [HumansTheory]
    [Xunit.InlineData("Doors open @ noon")]
    [Xunit.InlineData("WHERE u.\"Id\" = @p0")]
    [Xunit.InlineData("chart@1.2.3")]
    public void Enrich_TextWithoutAddress_LeftUntouched(string text)
    {
        var logEvent = CreateLogEvent("Reason", text);

        _enricher.Enrich(logEvent, new SimplePropertyFactory());

        ((ScalarValue)logEvent.Properties["Reason"]).Value.Should().Be(text);
    }

    /// <summary>The message as a sink gets it from the app's own logging pipeline.</summary>
    private static string Log(string template, object value)
    {
        var sink = new InMemoryLogSink();
        using var logger = new LoggerConfiguration().Enrich.With<PiiRedactionEnricher>().WriteTo.Sink(sink).CreateLogger();
        logger.Warning(template, value);
        return sink.GetEvents().Single().RenderMessage(CultureInfo.InvariantCulture);
    }

    private static LogEvent CreateLogEvent(string propertyName, object? propertyValue) => new(
        timestamp: DateTimeOffset.UtcNow,
        level: LogEventLevel.Information,
        exception: null,
        messageTemplate: new MessageTemplate("test", []),
        properties: [new LogEventProperty(propertyName, new ScalarValue(propertyValue))]);

    private sealed class SimplePropertyFactory : ILogEventPropertyFactory
    {
        public LogEventProperty CreateProperty(string name, object? value, bool destructureObjects = false)
            => new(name, new ScalarValue(value));
    }
}
