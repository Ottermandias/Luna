using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

#pragma warning disable RS2008

namespace Luna.Generators;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CreatableServiceRule : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var marker = start.Compilation.GetTypeByMetadataName("Luna.ICreatableService");
            if (marker is null)
                return;

            start.RegisterSymbolAction(symbolContext => AnalyzeType(symbolContext, marker), SymbolKind.NamedType);
        });
    }

    private static void AnalyzeType(SymbolAnalysisContext context, INamedTypeSymbol marker)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct or TypeKind.Interface)
         || !IsExported(type)
         || !type.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, marker)))
            return;

        var factories = type.GetMembers("Create").OfType<IMethodSymbol>()
            .Where(m => m.MethodKind is MethodKind.Ordinary
             && m is
                {
                    IsStatic             : true,
                    IsAbstract           : false,
                    DeclaredAccessibility: Accessibility.Public,
                    IsGenericMethod      : false,
                    ReturnsByRef         : false,
                    ReturnsByRefReadonly : false,
                }
             && SymbolEqualityComparer.Default.Equals(m.ReturnType, type))
            .ToArray();

        if (factories.Length is 1 && factories[0].Parameters.All(p => p.RefKind is RefKind.None && CanResolve(p.Type)))
            return;

        var location = type.Locations.FirstOrDefault(l => l.IsInSource);
        if (location is not null)
            context.ReportDiagnostic(Diagnostic.Create(Rule, location, type.Name));
    }

    private static bool CanResolve(ITypeSymbol type)
        => type is
        {
            IsRefLikeType: false,
            TypeKind: not (TypeKind.Pointer or TypeKind.FunctionPointer),
            SpecialType: not (SpecialType.System_TypedReference or SpecialType.System_ArgIterator or SpecialType.System_RuntimeArgumentHandle),
        };

    private static bool IsExported(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.DeclaredAccessibility is not Accessibility.Public)
                return false;
        }

        return true;
    }

    private static readonly DiagnosticDescriptor Rule = new("Luna05", "Invalid creatable service factory",
        "Service '{0}' must declare exactly one public static, non-generic Create method returning the service type by value, with parameters that can be resolved through dependency injection (no ref, in, out, pointer, or ref-like parameters)",
        "Usage", DiagnosticSeverity.Error, true);
}
