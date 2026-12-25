using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Humans.Analyzers.Internal.Rules;

/// <summary>
/// HUM0076 — a repository never sorts for display; the controller does. A sort the query itself needs (paging, top-N,
/// a canonical stored order) carries <c>// arch:db-sort-ok</c> and its reason, on its line or the line above.
/// </summary>
internal static class RepositoryDisplaySortRule
{
    public const string DiagnosticId = "HUM0076";

    private const string AllowMarker = "arch:db-sort-ok";
    private const string RepositoryInterfaceFullName = "Humans.Base.Interfaces.Repositories.IRepository";

    private static readonly ImmutableHashSet<string> SortMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "OrderBy", "OrderByDescending", "ThenBy", "ThenByDescending", "Order", "OrderDescending");

    public static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticId,
        title: "Display sort in a repository",
        messageFormat: "'{0}' sorts with {1}. Sort for display in the controller; if the query itself needs the order, say why in a '// arch:db-sort-ok' comment on this line or the one above.",
        category: AnalyzerCategories.Architecture,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "docs/architecture/design-rules.md, Controllers, services and URLs: display order belongs to the controller.");

    public static void Register(CompilationStartAnalysisContext context)
    {
        if (context.Compilation.GetTypeByMetadataName(RepositoryInterfaceFullName) is not { } repositoryMarker)
            return;

        var sorters = ImmutableArray.CreateBuilder<INamedTypeSymbol>();
        foreach (var name in new[] { "System.Linq.Enumerable", "System.Linq.Queryable" })
        {
            if (context.Compilation.GetTypeByMetadataName(name) is { } type)
                sorters.Add(type);
        }

        var linq = sorters.ToImmutable();
        // Query syntax reaches here too: "orderby" is an OrderBy invocation in the operation tree.
        context.RegisterOperationAction(ctx => Analyze(ctx, linq, repositoryMarker), OperationKind.Invocation);
    }

    private static void Analyze(
        OperationAnalysisContext context, ImmutableArray<INamedTypeSymbol> linq, INamedTypeSymbol repositoryMarker)
    {
        var method = ((IInvocationOperation)context.Operation).TargetMethod;
        if (!SortMethods.Contains(method.Name) || !linq.Contains(method.ContainingType, SymbolEqualityComparer.Default))
            return;

        if (FindRepository(context.ContainingSymbol.ContainingType, repositoryMarker) is not { } repository)
            return;

        var location = SortLocation(context.Operation.Syntax);
        if (IsMarked(location))
            return;

        context.ReportDiagnostic(Diagnostic.Create(Rule, location, repository.Name, method.Name));
    }

    /// <summary>The repository the code belongs to, a type nested in one included.</summary>
    private static INamedTypeSymbol? FindRepository(INamedTypeSymbol? type, INamedTypeSymbol repositoryMarker)
    {
        for (; type is not null; type = type.ContainingType)
        {
            if (type.AllInterfaces.Contains(repositoryMarker, SymbolEqualityComparer.Default))
                return type;
        }

        return null;
    }

    /// <summary>The method name in a call chain, not the start of the chain, which can be many lines up.</summary>
    private static Location SortLocation(SyntaxNode syntax) =>
        syntax is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access }
            ? access.Name.GetLocation()
            : syntax.GetLocation();

    private static bool IsMarked(Location location)
    {
        var lines = location.SourceTree!.GetText().Lines;
        var line = location.GetLineSpan().StartLinePosition.Line;
        return HasMarker(line) || (line > 0 && HasMarker(line - 1));

        bool HasMarker(int index) =>
            lines[index].ToString().IndexOf(AllowMarker, StringComparison.Ordinal) >= 0;
    }
}
