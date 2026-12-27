using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Humans.DemoData.Telling;

namespace Humans.DemoData;

/// <summary>What was asked for on the command line; <see cref="Help"/> explains each.</summary>
internal sealed record Options(StartingCase Start, bool Fresh, bool Throwaway, string? Name, int? Port, string? Pages)
{
    public static string Help => $"""
        dotnet run --project tests/Humans.DemoData [-- options]

          --at <case>      {string.Join("\n                   ", StartingCase.All.Select(c => $"{c.Name,-8} {c.Shows}"))}
          --fresh          wipe that case and fill it again
          --throwaway      keep nothing after the demo stops
          --name <word>    a kept demo of its own, beside the one you get without this
          --port <number>  default 5080, or a free one when that is taken
          --pages <file>   once the app is open, write its pages, people and records there as JSON
        """;

    public static bool TryParse(string[] args, [NotNullWhen(true)] out Options? options)
    {
        options = null;
        var start = StartingCase.Signup;
        bool fresh = false, throwaway = false;
        string? name = null;
        int? port = null;
        string? pages = null;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--fresh":
                    fresh = true;
                    break;
                case "--throwaway":
                    throwaway = true;
                    break;
                case "--name" when i + 1 < args.Length && args[i + 1].All(char.IsAsciiLetterOrDigit):
                    name = args[++i];
                    break;
                case "--at" when i + 1 < args.Length
                    && StartingCase.All.FirstOrDefault(c => string.Equals(c.Name, args[i + 1], StringComparison.OrdinalIgnoreCase)) is { } named:
                    start = named;
                    i++;
                    break;
                case "--port" when i + 1 < args.Length
                    && int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var number):
                    port = number;
                    i++;
                    break;
                case "--pages" when i + 1 < args.Length:
                    // Made complete now: the program changes its folder before it writes.
                    pages = Path.GetFullPath(args[++i]);
                    break;
                default:
                    return false;
            }
        }

        options = new Options(start, fresh, throwaway, name, port, pages);
        return true;
    }
}
