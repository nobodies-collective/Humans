using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Humans.Analyzers.Internal.Rules;

/// <summary>
/// HUM0077 — a service caches through its section's caching decorator or not at all; it never holds
/// <c>IMemoryCache</c>.
/// </summary>
internal static class ServiceMemoryCacheRule
{
    public const string DiagnosticId = "HUM0077";

    private const string MemoryCacheFullName = "Microsoft.Extensions.Caching.Memory.IMemoryCache";

    /// <summary>Reviewed exceptions, debt being retired: the list only shrinks.</summary>
    private static readonly ImmutableHashSet<string> Allowed = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        // A short-lived send limit, not a read cache.
        "Humans.Camps.Services.CampContactService",
        // Documents fetched from GitHub: neither service owns a table a decorator could mirror.
        "Humans.Consent.Services.LegalDocumentService",
        "Humans.Guide.Services.GuideContentService");

    public static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticId,
        title: "Service holds IMemoryCache",
        messageFormat: "'{0}' takes IMemoryCache. Cache through the section's TrackedCache decorator, or not at all.",
        category: AnalyzerCategories.Architecture,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "docs/architecture/design-rules.md, Section caching pattern: the inner service is cache-unaware.");

    public static void Register(CompilationStartAnalysisContext context)
    {
        if (context.Compilation.GetTypeByMetadataName(MemoryCacheFullName) is not { } memoryCache)
            return;

        var markers = ImmutableArray.CreateBuilder<INamedTypeSymbol>();
        foreach (var name in new[] { "Humans.Base.Interfaces.IApplicationService", "Humans.Base.Interfaces.IOrchestrator" })
        {
            if (context.Compilation.GetTypeByMetadataName(name) is { } marker)
                markers.Add(marker);
        }

        var services = markers.ToImmutable();
        context.RegisterSymbolAction(ctx => Analyze(ctx, memoryCache, services), SymbolKind.NamedType);
    }

    private static void Analyze(
        SymbolAnalysisContext context, INamedTypeSymbol memoryCache, ImmutableArray<INamedTypeSymbol> markers)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class
            || !type.AllInterfaces.Any(i => markers.Contains(i, SymbolEqualityComparer.Default))
            || Allowed.Contains(type.ToDisplayString()))
            return;

        var taken = type.InstanceConstructors.SelectMany(c => c.Parameters)
            .Where(p => IsMemoryCache(p.Type))
            .Cast<ISymbol>()
            .Concat(type.GetMembers().OfType<IFieldSymbol>().Where(f => !f.IsImplicitlyDeclared && IsMemoryCache(f.Type)))
            .FirstOrDefault();
        if (taken is not null)
            context.ReportDiagnostic(Diagnostic.Create(Rule, taken.Locations[0], type.Name));

        bool IsMemoryCache(ITypeSymbol candidate) =>
            SymbolEqualityComparer.Default.Equals(candidate, memoryCache)
            || candidate.AllInterfaces.Contains(memoryCache, SymbolEqualityComparer.Default);
    }
}
