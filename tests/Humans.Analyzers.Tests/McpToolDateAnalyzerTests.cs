using AwesomeAssertions;

namespace Humans.Analyzers.Tests;

public class McpToolDateAnalyzerTests
{
    private const string Stubs = """
        namespace NodaTime
        {
            public readonly struct Instant { public string ToIso() => ""; }
            public readonly struct LocalDate { }
        }

        namespace ModelContextProtocol.Server
        {
            public sealed class McpServerToolAttribute : System.Attribute { }
        }

        """;

    private static async Task<IReadOnlyList<string>> ReportedAsync(string member)
    {
        var source = $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            using ModelContextProtocol.Server;
            using NodaTime;

            {{Stubs}}
            namespace Humans.Sample.Mcp
            {
                public record Clean(Guid Id, string On);
                public record Dated(Guid Id, Instant At);
                public record Outer(IReadOnlyList<Dated> Rows);
                public record Derived(string Name) : Dated(Guid.Empty, default);
                public record Loop(Loop? Next, string Name);

                public sealed class SampleTool
                {
                    {{member}}
                }
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(new McpToolDateAnalyzer(), "Humans.Sample", source);
        return [.. diagnostics.Select(d => d.GetMessage(System.Globalization.CultureInfo.InvariantCulture))];
    }

    [HumansTheory]
    [Xunit.InlineData("Instant")]
    [Xunit.InlineData("LocalDate?")]
    [Xunit.InlineData("DateTime")]
    [Xunit.InlineData("DateTimeOffset")]
    [Xunit.InlineData("Task<Dated>")]
    [Xunit.InlineData("Task<IReadOnlyList<Dated>>")]
    [Xunit.InlineData("Dated[]")]
    [Xunit.InlineData("Outer")]
    [Xunit.InlineData("Derived")]
    [Xunit.InlineData("Dictionary<string, LocalDate>")]
    public async Task Tool_ResultHoldsDate_IsReported(string result) =>
        (await ReportedAsync($"[McpServerTool] public {result} Read() => default!;")).Should().ContainSingle();

    [HumansTheory]
    [Xunit.InlineData("Task<Clean>")]
    [Xunit.InlineData("Task<IReadOnlyList<Clean>>")]
    [Xunit.InlineData("Loop")]
    [Xunit.InlineData("string")]
    [Xunit.InlineData("Task")]
    public async Task Tool_ResultHoldsNoDate_IsClean(string result) =>
        (await ReportedAsync($"[McpServerTool] public {result} Read() => default!;")).Should().BeEmpty();

    [HumansTheory]
    [Xunit.InlineData("return new { At = default(Instant) };")]
    [Xunit.InlineData("return new[] { 1 }.Select(i => new { i, At = default(Instant) }).ToArray();")]
    [Xunit.InlineData("return id == 1 ? new Clean(Guid.Empty, \"\") : (object)new Outer([]);")]
    [Xunit.InlineData("return id switch { 1 => \"none\", _ => new Outer([]) };")]
    public async Task ObjectTool_ReturnsDate_IsReported(string statement) =>
        (await ReportedAsync($"[McpServerTool] public async Task<object> Read(int id) {{ await Task.Yield(); {statement} }}"))
            .Should().ContainSingle();

    [HumansTheory]
    [Xunit.InlineData("return new { On = default(Instant).ToIso() };")]
    [Xunit.InlineData("return new[] { new Dated(Guid.Empty, default) }.OrderBy(d => (object)d.At).Select(d => d.Id).ToArray();")]
    public async Task ObjectTool_ReturnsNoDate_IsClean(string statement) =>
        (await ReportedAsync($"[McpServerTool] public async Task<object> Read(int id) {{ await Task.Yield(); {statement} }}"))
            .Should().BeEmpty();

    [HumansFact]
    public async Task Method_NotATool_IsClean() =>
        (await ReportedAsync("public Instant Read() => default;")).Should().BeEmpty();
}
