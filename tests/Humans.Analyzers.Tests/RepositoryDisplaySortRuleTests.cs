using AwesomeAssertions;

namespace Humans.Analyzers.Tests;

public class RepositoryDisplaySortRuleTests
{
    private const string Stubs = """
        namespace Humans.Base.Interfaces.Repositories
        {
            public interface IRepository { }
        }

        """;

    private static async Task<IReadOnlyList<string>> SortsReportedAsync(string body, string bases = " : IRepository")
    {
        var source = $$"""
            using System.Collections.Generic;
            using System.Linq;
            using Humans.Base.Interfaces.Repositories;

            {{Stubs}}
            namespace Humans.Sample.Data
            {
                public sealed record Row(string Name, int Rank, List<Row> Children);

                public sealed class RowRepository{{bases}}
                {
                    private readonly IQueryable<Row> _rows = null!;
                    private readonly List<string> _names = null!;

                    {{body}}
                }
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(new SectionRulesAnalyzer(), "Humans.Sample", source);
        return [.. diagnostics.Where(d => string.Equals(d.Id, "HUM0079", StringComparison.Ordinal))
            .Select(d => d.Location.SourceTree!.GetText().ToString(d.Location.SourceSpan))];
    }

    [HumansTheory]
    [Xunit.InlineData("OrderBy", "_rows.OrderBy(r => r.Name)")]
    [Xunit.InlineData("OrderByDescending", "_rows.OrderByDescending(r => r.Name)")]
    [Xunit.InlineData("OrderBy", "_rows.ToList().OrderBy(r => r.Name)")]
    [Xunit.InlineData("Order", "_names.Order()")]
    [Xunit.InlineData("OrderDescending", "_names.OrderDescending()")]
    [Xunit.InlineData("OrderBy", "_rows.Select(r => r.Children.OrderBy(c => c.Rank))")]
    public async Task Repository_Sorts_IsReported(string method, string expression) =>
        (await SortsReportedAsync($"public object Get() => {expression};")).Should().Equal(method);

    [HumansFact]
    public async Task Repository_QuerySyntaxSort_IsReported() =>
        (await SortsReportedAsync("public object Get() => from r in _rows orderby r.Name select r;"))
            .Should().ContainSingle();

    [HumansFact]
    public async Task Repository_SortThenSort_ReportsEach() =>
        (await SortsReportedAsync("public object Get() => _rows.OrderBy(r => r.Name).ThenBy(r => r.Rank);"))
            .Should().BeEquivalentTo("OrderBy", "ThenBy");

    [HumansFact]
    public async Task NestedType_InRepository_IsReported() =>
        (await SortsReportedAsync("private static class Query { public static object By(IQueryable<Row> rows) => rows.OrderBy(r => r.Name); }"))
            .Should().ContainSingle();

    [HumansFact]
    public async Task Marker_LineAbove_IsAllowed() =>
        (await SortsReportedAsync("""
            public object Get() => _rows
                        // arch:db-sort-ok paging tie-breaker
                        .OrderBy(r => r.Name);
            """)).Should().BeEmpty();

    [HumansFact]
    public async Task Marker_SameLine_IsAllowed() =>
        (await SortsReportedAsync("public object Get() => _rows.OrderBy(r => r.Name); // arch:db-sort-ok top-N")).Should().BeEmpty();

    [HumansFact]
    public async Task Marker_TwoLinesAbove_CoversNothing() =>
        (await SortsReportedAsync("""
            // arch:db-sort-ok says nothing about the sort below
                    public object Get() => _rows
                        .OrderBy(r => r.Name);
            """)).Should().ContainSingle();

    [HumansFact]
    public async Task NonRepository_Sorts_IsClean() =>
        (await SortsReportedAsync("public object Get() => _rows.OrderBy(r => r.Name);", bases: "")).Should().BeEmpty();

    [HumansFact]
    public async Task Repository_OwnOrderByMethod_IsClean() =>
        (await SortsReportedAsync("private object OrderBy(string column) => column; public object Get() => OrderBy(\"x\");"))
            .Should().BeEmpty();
}
