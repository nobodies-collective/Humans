using AwesomeAssertions;

namespace Humans.Analyzers.Tests;

public class DemoDataBackDoorAnalyzerTests
{
    private const string Section = """
        namespace Microsoft.EntityFrameworkCore
        {
            public class DbContext { }
            public class DbSet<T> { }
        }

        namespace Humans.Base.Interfaces.Repositories
        {
            public interface IRepository { }
        }

        namespace Humans.Shifts
        {
            public class Shift { public int Seats { get; set; } }
            public class ShiftsDbContext : Microsoft.EntityFrameworkCore.DbContext
            {
                public Microsoft.EntityFrameworkCore.DbSet<Shift> Shifts { get; set; } = null!;
            }
            public interface IShiftRepository : Humans.Base.Interfaces.Repositories.IRepository { void Add(); }
            public interface IShiftService { ShiftResult Create(int seats); }
            public record ShiftResult(int Id, Shift Shift);
        }
        """;

    private static async Task<IEnumerable<string>> FlaggedAsync(string body, string assembly = "Humans.DemoData")
    {
        var source = $$"""
            using Humans.Shifts;

            internal static class Scene
            {
                {{body}}
            }
            """;
        var diagnostics = await AnalyzerTestHarness.RunAsync(new DemoDataBackDoorAnalyzer(), assembly, source, referencedSource: Section);
        return diagnostics.Select(d => d.GetMessage().Split('\'')[1]).Distinct(StringComparer.Ordinal);
    }

    [HumansFact]
    public async Task Analyze_Repository_Fires() =>
        (await FlaggedAsync("public static void Play(IShiftRepository shifts) => shifts.Add();")).Should().Equal("IShiftRepository");

    [HumansFact]
    public async Task Analyze_DbContext_Fires() =>
        (await FlaggedAsync("public static object Play() => new ShiftsDbContext();")).Should().Equal("ShiftsDbContext");

    [HumansFact]
    public async Task Analyze_EntityRead_Fires() =>
        (await FlaggedAsync("public static int Play(IShiftService shifts) => shifts.Create(4).Shift.Seats;")).Should().Equal("Shift");

    [HumansFact]
    public async Task Analyze_Service_IsSilent() =>
        (await FlaggedAsync("public static int Play(IShiftService shifts) => shifts.Create(4).Id;")).Should().BeEmpty();

    [HumansFact]
    public async Task Analyze_OtherAssembly_IsSilent() =>
        (await FlaggedAsync("public static object Play() => new ShiftsDbContext();", "Humans.Shifts.Tests")).Should().BeEmpty();
}
