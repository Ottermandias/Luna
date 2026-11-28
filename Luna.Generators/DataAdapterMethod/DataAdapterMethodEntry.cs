using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Luna.Generators;

internal readonly struct DataAdapterMethodEntry(
    ExpressionSyntax target,
    MethodKind kind,
    bool isIndexer,
    (TypeSyntax Type, bool IsReferenceType)[] parameters,
    TypeSyntax? returnType,
    bool returnIsReferenceType,
    Location? location,
    int id,
    bool disposeOnFailure,
    bool alwaysAlive,
    string? subscriptionEvent,
    string? unsubscriptionEvent,
    INamedTypeSymbol? enumType,
    IFieldSymbol? enumMember)
{
    public readonly ExpressionSyntax Target                = target;
    public readonly MethodKind       Kind                  = kind;
    public readonly bool             IsIndexer             = isIndexer;
    public readonly TypeSyntax?      ReturnType            = returnType;
    public readonly bool             ReturnIsReferenceType = returnIsReferenceType;
    public readonly Location?        Location              = location;

    public readonly (TypeSyntax Type, bool IsReferenceType)[] Parameters = parameters;

    public readonly int               Id           = id;
    public readonly INamedTypeSymbol? IdEnumType   = enumType;
    public readonly IFieldSymbol?     IdEnumMember = enumMember;

    public readonly string SubscriptionEvent   = subscriptionEvent ?? string.Empty;
    public readonly string UnsubscriptionEvent = unsubscriptionEvent ?? string.Empty;

    public int Arity
        => Parameters.Length;

    public bool IsEvent
        => Kind is MethodKind.EventAdd;

    public bool IsFunction
        => ReturnType is not null;

    public bool DisposeOnFailure
        => disposeOnFailure;

    public bool AlwaysAlive
        => alwaysAlive;

    internal DataAdapterMethodEntry(IMethodSymbol method, int id, bool disposeOnFailure, bool alwaysAlive,
        string? subscriptionEvent, string? unsubscriptionEvent, INamedTypeSymbol? enumType, IFieldSymbol? enumMember)
        : this((method.AssociatedSymbol?.Name ?? method.Name).IdentifierName(), method.MethodKind,
            method.AssociatedSymbol is IPropertySymbol { IsIndexer: true }, GetParameters(method),
            method.ReturnsVoid ? null : method.ReturnType.GetTypeSyntax(), method.ReturnType.IsReferenceType,
            method.Locations.FirstOrDefault(), id, disposeOnFailure, alwaysAlive, subscriptionEvent, unsubscriptionEvent, enumType, enumMember)
    { }

    internal DataAdapterMethodEntry(int id, ExpressionSyntax target, TypeSyntax[] parameters, bool alwaysAlive = false)
        : this(target, MethodKind.Ordinary, false, [.. parameters.Select(static t => (t, false))], null, false,
            null, id, false, alwaysAlive, null, null, null, null)
    { }

    private static (TypeSyntax Type, bool IsReferenceType)[] GetParameters(IMethodSymbol method)
    {
        if (method.AssociatedSymbol is IEventSymbol @event)
            return
            [
                (@event.Type.GetTypeSyntax(), @event.Type.IsReferenceType),
                (SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.BoolKeyword)), false),
            ];

        return [.. method.Parameters.Select(static p => (p.Type.GetTypeSyntax(), p.Type.IsReferenceType))];
    }

    internal static bool TryCreate(SourceProductionContext context, IMethodSymbol method, out DataAdapterMethodEntry entry)
    {
        entry = default;
        if (method.MethodKind is not MethodKind.Ordinary and not MethodKind.PropertyGet and not MethodKind.EventAdd)
            return DataAdapterValidation.Invalid(context, method, "only ordinary methods, events, and property getters are supported");

        if (method.IsGenericMethod)
            return DataAdapterValidation.Invalid(context, method, "generic methods are not supported");

        if (method.Parameters.Length > 9)
            return DataAdapterValidation.Invalid(context, method, "at most 9 parameters are supported");

        if (method.Parameters.Any(static p => p.RefKind is not RefKind.None))
            return DataAdapterValidation.Invalid(context, method, "ref, in and out parameters are not supported");

        if (method.ReturnsByRef || method.ReturnsByRefReadonly)
            return DataAdapterValidation.Invalid(context, method, "ref returns are not supported");

        if (method.MethodKind is MethodKind.EventAdd)
        {
            var @event = (IEventSymbol)method.AssociatedSymbol!;
            if (!@event.DeclaringSyntaxReferences.Any(static r => r.GetSyntax() is VariableDeclaratorSyntax
                {
                    Parent.Parent: EventFieldDeclarationSyntax,
                }))
                return DataAdapterValidation.Invalid(context, method, "only field-like events are supported");
        }

        var attribute = method.GetAttributes()
            .FirstOrDefault(static a => a.AttributeClass?.ToDisplayString() == AdapterMethodAttribute.MetadataName);
        attribute ??= method.AssociatedSymbol?.GetAttributes()
            .FirstOrDefault(static a => a.AttributeClass?.ToDisplayString() == AdapterMethodAttribute.MetadataName);

        if (attribute?.ConstructorArguments.Length is not 1
         || !TryGetMethodId(attribute.ConstructorArguments[0], out var id, out var enumType, out var enumMember))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DataAdapterValidation.InvalidMethodId,
                method.Locations.FirstOrDefault(),
                method.ToDisplayString()));

            return false;
        }

        entry = new DataAdapterMethodEntry(method, id,
            attribute.GetNamedArgument("DisposeOnFailure") is true,
            attribute.GetNamedArgument("AlwaysAlive") is true,
            attribute.GetNamedArgument("SubscribeEvent") as string,
            attribute.GetNamedArgument("UnsubscribeEvent") as string,
            enumType, enumMember);
        return true;
    }

    private static bool TryGetMethodId(TypedConstant value, out int id, out INamedTypeSymbol? enumType, out IFieldSymbol? enumMember)
    {
        id         = 0;
        enumType   = null;
        enumMember = null;

        if (value.Value is null)
            return false;

        if (value.Kind is not (TypedConstantKind.Primitive or TypedConstantKind.Enum))
            return false;

        try
        {
            id = Convert.ToInt32(value.Value, CultureInfo.InvariantCulture);
        }
        catch (Exception)
        {
            return false;
        }

        if (value.Kind is not TypedConstantKind.Enum || value.Type is not INamedTypeSymbol type)
            return true;

        var matchingId = id;
        enumType = type;
        enumMember = type.GetMembers()
            .OfType<IFieldSymbol>()
            .FirstOrDefault(f
                => f.HasConstantValue
             && f.ConstantValue is not null
             && Convert.ToInt32(f.ConstantValue, CultureInfo.InvariantCulture) == matchingId);

        if (enumMember is null)
            enumType = null;
        return true;
    }
}
