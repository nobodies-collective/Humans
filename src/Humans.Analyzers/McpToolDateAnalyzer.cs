using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Humans.Analyzers;

/// <summary>
/// HUM0078 — an MCP tool gives dates as ISO text. The MCP library serializes results with its own options, which know
/// no NodaTime and write an <c>Instant</c> as <c>{}</c>.
/// </summary>
/// <remarks>
/// The declared result type is followed through generics and the members of our own types. A tool declared to return
/// <c>object</c> says nothing there, so its return statements are read instead.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class McpToolDateAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "HUM0078";

    private const string ToolAttributeFullName = "ModelContextProtocol.Server.McpServerToolAttribute";

    private static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticId,
        title: "MCP tool result holds a date type",
        messageFormat: "'{0}' returns a '{1}', which the MCP library cannot write. Give the date as ISO text.",
        category: AnalyzerCategories.Architecture,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "The MCP library's JSON options know no NodaTime: an Instant reaches the agent as {}.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (start.Compilation.GetTypeByMetadataName(ToolAttributeFullName) is not { } toolAttribute)
                return;

            start.RegisterSymbolAction(ctx => AnalyzeMethod(ctx, toolAttribute), SymbolKind.Method);
            start.RegisterOperationAction(ctx => AnalyzeReturn(ctx, toolAttribute), OperationKind.Return);
        });
    }

    private static void AnalyzeMethod(SymbolAnalysisContext context, INamedTypeSymbol toolAttribute)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (IsTool(method, toolAttribute) && FindDateType(method.ReturnType, []) is { } date)
            context.ReportDiagnostic(Diagnostic.Create(Rule, method.Locations[0], method.Name, date.Name));
    }

    private static void AnalyzeReturn(OperationAnalysisContext context, INamedTypeSymbol toolAttribute)
    {
        if (context.ContainingSymbol is not IMethodSymbol method
            || context.Operation is not IReturnOperation { ReturnedValue: { Type.SpecialType: SpecialType.System_Object } value }
            || !IsTool(method, toolAttribute)
            || IsInNestedFunction(context.Operation))
            return;

        foreach (var returned in ReturnedValues(value))
        {
            if (returned.Type is { } type && FindDateType(type, []) is { } date)
                context.ReportDiagnostic(Diagnostic.Create(Rule, returned.Syntax.GetLocation(), method.Name, date.Name));
        }
    }

    private static bool IsTool(IMethodSymbol method, INamedTypeSymbol toolAttribute) =>
        method.GetAttributes().Any(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, toolAttribute));

    private static bool IsInNestedFunction(IOperation operation)
    {
        for (var parent = operation.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is IAnonymousFunctionOperation or ILocalFunctionOperation)
                return true;
        }

        return false;
    }

    /// <summary>The values behind the conversion to <c>object</c>, one per branch.</summary>
    private static IEnumerable<IOperation> ReturnedValues(IOperation value) => value switch
    {
        IConversionOperation conversion => ReturnedValues(conversion.Operand),
        IConditionalOperation { WhenFalse: { } whenFalse } conditional =>
            ReturnedValues(conditional.WhenTrue).Concat(ReturnedValues(whenFalse)),
        ICoalesceOperation coalesce => ReturnedValues(coalesce.Value).Concat(ReturnedValues(coalesce.WhenNull)),
        ISwitchExpressionOperation @switch => @switch.Arms.SelectMany(arm => ReturnedValues(arm.Value)),
        _ => [value],
    };

    private static ITypeSymbol? FindDateType(ITypeSymbol type, HashSet<ITypeSymbol> seen)
    {
        if (type is IArrayTypeSymbol array)
            return FindDateType(array.ElementType, seen);
        if (type is not INamedTypeSymbol named || !seen.Add(named))
            return null;
        if (IsDateType(named))
            return named;

        var members = IsOurs(named) ? PublicPropertyTypes(named) : [];
        return named.TypeArguments.Concat(members).Select(t => FindDateType(t, seen)).FirstOrDefault(t => t is not null);
    }

    private static bool IsDateType(INamedTypeSymbol type) =>
        type.ContainingNamespace is { } ns
        && (string.Equals(ns.ToDisplayString(), "NodaTime", StringComparison.Ordinal)
            || (string.Equals(ns.ToDisplayString(), "System", StringComparison.Ordinal)
                && type.Name is "DateTime" or "DateTimeOffset" or "DateOnly" or "TimeOnly"));

    private static bool IsOurs(INamedTypeSymbol type) =>
        type.IsAnonymousType || type.ContainingAssembly?.Name.StartsWith("Humans.", StringComparison.Ordinal) == true;

    private static IEnumerable<ITypeSymbol> PublicPropertyTypes(INamedTypeSymbol type)
    {
        for (INamedTypeSymbol? current = type; current is not null; current = current.BaseType)
        {
            foreach (var property in current.GetMembers().OfType<IPropertySymbol>())
            {
                if (property is { IsStatic: false, IsIndexer: false, DeclaredAccessibility: Accessibility.Public })
                    yield return property.Type;
            }
        }
    }
}
