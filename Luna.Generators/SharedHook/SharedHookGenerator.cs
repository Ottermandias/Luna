using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Luna.Generators;

/// <summary> Generates concrete native hooks and their shared-data wrappers. </summary>
[Generator]
public sealed class SharedHookGenerator : IIncrementalGenerator
{
#pragma warning disable RS2008
    private static readonly DiagnosticDescriptor Invalid = new("LUNAHOOK001", "Invalid shared hook",
        "Shared hook '{0}': {1}", "Luna.SharedHook", DiagnosticSeverity.Error, true);
#pragma warning restore RS2008

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput(static context
            => context.AddSource($"{nameof(SharedHookAttribute)}.g.cs", SharedHookAttribute.CreateAttribute().GetText(Encoding.UTF8)));
        var hooks = context.SyntaxProvider
            .ForAttributeWithMetadataName(SharedHookAttribute.MetadataName,
                static (n, _) => n is DelegateDeclarationSyntax,
                static (c, _) => c);
        context.RegisterSourceOutput(hooks, Generate);
    }

    private static void Generate(SourceProductionContext context, GeneratorAttributeSyntaxContext input)
    {
        var type = (INamedTypeSymbol)input.TargetSymbol;
        if (type.Arity is not 0)
        {
            Error("the native delegate must be non-generic");
            return;
        }

        for (var current = type.ContainingType; current is not null; current = current.ContainingType)
        {
            if (current.Arity is not 0
             || current.TypeKind is not TypeKind.Class
             || current.IsRecord
             || current.DeclaringSyntaxReferences.Any(r
                    => r.GetSyntax() is TypeDeclarationSyntax d && !d.Modifiers.Any(SyntaxKind.PartialKeyword)))
            {
                Error("containing types must be non-generic partial classes");
                return;
            }
        }

        if (input.Attributes[0].ConstructorArguments.FirstOrDefault().Value is not string name
         || !SyntaxFacts.IsValidIdentifier(name)
         || SyntaxFacts.GetKeywordKind(name) is not SyntaxKind.None)
        {
            Error("provide a valid, non-keyword class name");
            return;
        }

        var siblings = type.ContainingType is { } containing
            ? containing.GetTypeMembers()
            : type.ContainingNamespace.GetTypeMembers();
        if (siblings.Any(t => t.Name == name
             || t.GetAttributes().Any(a =>
                    a.AttributeClass?.ToDisplayString() is SharedHookAttribute.MetadataName
                 && a.ConstructorArguments.FirstOrDefault().Value is string other
                 && other == name
                 && !SymbolEqualityComparer.Default.Equals(t, type))))
        {
            Error("the generated class name is already used in this scope");
            return;
        }

        var signature = type.DelegateInvokeMethod!;
        if (!ValidDelegate(signature, out var error))
        {
            Error(error);
            return;
        }

        var source = new SharedHookEmitter(name, type).Generate();
        context.AddSource($"{type.FullyQualifiedMetadataName()}.SharedHook.g.cs", source.GetText(Encoding.UTF8));
        return;

        void Error(string message)
        {
            context.ReportDiagnostic(Diagnostic.Create(Invalid, type.Locations.FirstOrDefault(), type.Name, message));
        }
    }

    private static bool ValidDelegate(IMethodSymbol method, out string error)
    {
        if (method.ReturnsByRef || method.ReturnsByRefReadonly)
        {
            error = "ref returns are not supported";
            return false;
        }

        if (method.Parameters.Any(p => p.RefKind is not RefKind.None))
        {
            error = "ref, in, or out parameters are not supported";
            return false;
        }

        if (!method.ReturnsVoid && !Supported(method.ReturnType))
        {
            error = "the return type must be an unmanaged value; use nint for pointers";
            return false;
        }

        if (method.Parameters.Length > 9)
        {
            error = "at most nine function arguments are supported";
            return false;
        }

        if (method.Parameters.Any(p => !Supported(p.Type)))
        {
            error = "all parameters must be unmanaged value types; use nint for pointers";
            return false;
        }

        error = string.Empty;
        return true;

        static bool Supported(ITypeSymbol t)
        {
            return t.IsUnmanagedType
             && !t.IsRefLikeType
             && t.TypeKind is not (TypeKind.Pointer or TypeKind.FunctionPointer or TypeKind.Error)
             && t is not INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };
        }
    }
}
