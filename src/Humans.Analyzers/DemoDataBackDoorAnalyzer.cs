using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Humans.Analyzers.Internal;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Humans.Analyzers;

/// <summary>
/// HUM0076 — demo data is made the way people make it: through pages and services, which check it. A repository, a
/// DbContext or an entity would let it write what the app itself refuses.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DemoDataBackDoorAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "HUM0076";

    private const string DemoAssembly = "Humans.DemoData";
    private const string RepositoryFullName = "Humans.Base.Interfaces.Repositories.IRepository";
    private const string DbSetFullName = "Microsoft.EntityFrameworkCore.DbSet`1";

    public static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticId,
        title: "Demo data goes past the services",
        messageFormat: "'{0}' is a section's storage; make demo data through the section's pages or services, which check it",
        category: AnalyzerCategories.Structure,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description:
            "Humans.DemoData sees every section's internals. Repositories, DbContexts and entities stay closed to it: " +
            "data written past the services can be in a state the app never reaches.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(OnCompilationStart);
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        if (!string.Equals(context.Compilation.AssemblyName, DemoAssembly, StringComparison.Ordinal))
            return;

        var repository = context.Compilation.GetTypeByMetadataName(RepositoryFullName);
        var efDbContext = SectionDbContexts.ResolveEfDbContext(context.Compilation);
        var entities = efDbContext is null ? [] : EntitiesOf(context.Compilation, efDbContext);

        context.RegisterSyntaxNodeAction(
            ctx =>
            {
                var name = (SimpleNameSyntax)ctx.Node;
                if (name.FirstAncestorOrSelf<CrefSyntax>() is not null)
                    return;

                var symbol = ctx.SemanticModel.GetSymbolInfo(name, ctx.CancellationToken).Symbol;
                var type = (symbol as INamedTypeSymbol ?? symbol?.ContainingType)?.OriginalDefinition;
                if (type is not null
                    && (IsRepository(type, repository)
                        || (efDbContext is not null && SectionDbContexts.IsSectionDbContext(type, efDbContext))
                        || entities.Contains(type)))
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, name.GetLocation(), type.Name));
            },
            SyntaxKind.IdentifierName);
    }

    private static bool IsRepository(INamedTypeSymbol type, INamedTypeSymbol? repository) =>
        repository is not null
        && (SymbolEqualityComparer.Default.Equals(type, repository)
            || type.AllInterfaces.Contains(repository, SymbolEqualityComparer.Default));

    /// <summary>Everything a section keeps in a table: the element types of its context's sets.</summary>
    private static HashSet<ISymbol> EntitiesOf(Compilation compilation, INamedTypeSymbol efDbContext)
    {
        var dbSet = compilation.GetTypeByMetadataName(DbSetFullName);
        return new HashSet<ISymbol>(
            compilation.SourceModule.ReferencedAssemblySymbols
                .Where(a => a.Name.StartsWith("Humans.", StringComparison.Ordinal))
                .SelectMany(a => SectionDbContexts.DeclaredTypes(a.GlobalNamespace))
                .Where(t => SectionDbContexts.IsSectionDbContext(t, efDbContext))
                .SelectMany(t => t.GetMembers().OfType<IPropertySymbol>())
                .Select(p => p.Type)
                .OfType<INamedTypeSymbol>()
                .Where(t => SymbolEqualityComparer.Default.Equals(t.OriginalDefinition, dbSet))
                .Select(t => (ISymbol)t.TypeArguments[0].OriginalDefinition),
            SymbolEqualityComparer.Default);
    }
}
