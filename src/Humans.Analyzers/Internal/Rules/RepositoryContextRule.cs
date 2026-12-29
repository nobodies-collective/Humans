using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Humans.Analyzers.Internal.Rules;

/// <summary>
/// HUM0082 — a repository opens a context per call through <c>IDbContextFactory</c>; it never takes or keeps one.
/// </summary>
internal static class RepositoryContextRule
{
    public const string DiagnosticId = "HUM0082";

    private const string RepositoryInterfaceFullName = "Humans.Base.Interfaces.Repositories.IRepository";

    public static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticId,
        title: "Repository holds a DbContext",
        messageFormat: "'{0}' holds a {1}. Derive from SectionRepository and open a context per call through IDbContextFactory.",
        category: AnalyzerCategories.Architecture,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "docs/architecture/design-rules.md, Repository rules: a repository is a singleton, and a DbContext is short-lived and not thread-safe.");

    public static void Register(CompilationStartAnalysisContext context)
    {
        if (SectionDbContexts.ResolveEfDbContext(context.Compilation) is not { } efDbContext
            || context.Compilation.GetTypeByMetadataName(RepositoryInterfaceFullName) is not { } repositoryMarker)
            return;

        context.RegisterSymbolAction(ctx => Analyze(ctx, efDbContext, repositoryMarker), SymbolKind.NamedType);
    }

    private static void Analyze(
        SymbolAnalysisContext context, INamedTypeSymbol efDbContext, INamedTypeSymbol repositoryMarker)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || !type.AllInterfaces.Contains(repositoryMarker, SymbolEqualityComparer.Default))
            return;

        var held = type.InstanceConstructors.SelectMany(c => c.Parameters).Cast<ISymbol>()
            .Concat(type.GetMembers().Where(m => !m.IsImplicitlyDeclared))
            .FirstOrDefault(m => IsContext(TypeOf(m)));
        if (held is not null)
            context.ReportDiagnostic(Diagnostic.Create(Rule, held.Locations[0], type.Name, TypeOf(held)!.Name));

        bool IsContext(ITypeSymbol? candidate) =>
            SymbolEqualityComparer.Default.Equals(candidate, efDbContext)
            || SectionDbContexts.IsSectionDbContext(candidate, efDbContext);

        static ITypeSymbol? TypeOf(ISymbol symbol) => symbol switch
        {
            IParameterSymbol parameter => parameter.Type,
            IFieldSymbol field => field.Type,
            IPropertySymbol property => property.Type,
            _ => null,
        };
    }
}
