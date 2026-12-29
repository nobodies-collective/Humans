using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Humans.Analyzers.Internal.Rules;

/// <summary>
/// HUM0081 — an entity is internal to its section. Inside the section a service may return one; no other section can
/// name it, so the compiler keeps it out of every public signature.
/// </summary>
/// <remarks>
/// <c>User</c> and <c>UserEmail</c> sit in Base, so they must be public; HUM0039 keeps the other sections off them.
/// </remarks>
internal static class EntityVisibilityRule
{
    public const string DiagnosticId = "HUM0081";

    private const string DbSetFullName = "Microsoft.EntityFrameworkCore.DbSet`1";
    private const string BaseAssembly = "Humans.Base";

    public static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticId,
        title: "Entity is public",
        messageFormat: "'{0}' is an entity, so other sections must not see it. Make it internal, and give them a DTO if they need the data.",
        category: AnalyzerCategories.Architecture,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "docs/architecture/design-rules.md, DTO and view model boundary: an entity that leaves its section couples the section's tables to another section's code.");

    public static void Register(CompilationStartAnalysisContext context)
    {
        if (SectionDbContexts.ResolveEfDbContext(context.Compilation) is not { } efDbContext
            || context.Compilation.GetTypeByMetadataName(DbSetFullName) is not { } dbSet)
            return;

        context.RegisterSymbolAction(ctx => Analyze(ctx, efDbContext, dbSet), SymbolKind.Property);
    }

    private static void Analyze(SymbolAnalysisContext context, INamedTypeSymbol efDbContext, INamedTypeSymbol dbSet)
    {
        var property = (IPropertySymbol)context.Symbol;
        if (property.Type is not INamedTypeSymbol set
            || !SymbolEqualityComparer.Default.Equals(set.OriginalDefinition, dbSet)
            || set.TypeArguments[0] is not INamedTypeSymbol entity
            || !SectionDbContexts.IsSectionDbContext(property.ContainingType, efDbContext))
            return;

        // A framework entity (Data Protection's keys) is public by necessity, and no section's own.
        var assembly = entity.ContainingAssembly.Name;
        if (!assembly.StartsWith("Humans.", StringComparison.Ordinal)
            || string.Equals(assembly, BaseAssembly, StringComparison.Ordinal))
            return;

        for (var type = entity; type is not null; type = type.ContainingType)
        {
            if (type.DeclaredAccessibility != Accessibility.Public)
                return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, property.Locations[0], entity.Name));
    }
}
