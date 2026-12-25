using System.Text.Json;
using AwesomeAssertions;
using Humans.Backdoor.Controllers;
using Humans.Base.Logging;
using Microsoft.AspNetCore.Mvc;
using Serilog.Events;
using Serilog.Parsing;

namespace Humans.Backdoor.Tests.Controllers;

public sealed class BackdoorLogsControllerTests
{
    [HumansFact]
    public void Get_AddressInException_IsMasked()
    {
        var sink = new InMemoryLogSink();
        sink.Emit(new LogEvent(DateTimeOffset.UtcNow, LogEventLevel.Error, new InvalidOperationException("No mailbox nova@example.org"),
            new MessageTemplateParser().Parse("Mail bounced"), []));

        var body = JsonSerializer.Serialize(new BackdoorLogsController(sink).Get().Should().BeOfType<OkObjectResult>().Subject.Value);

        body.Should().Contain("no***@example.org").And.NotContain("nova@");
    }
}
