using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Luna.Generators;

internal static class SharedHookAttribute
{
    public const string MetadataName = $"Luna.Generators.{nameof(SharedHookAttribute)}";

    public static CompilationUnitSyntax CreateAttribute()
    {
        var @namespace = SyntaxFactory.LunaGeneratorsNamespace();
        var embedded   = SyntaxFactory.Embedded();
        var generated  = SyntaxFactory.Generated();
        var usage      = SyntaxFactory.AttributeUsage(AttributeTargets.Delegate);
        var comment =
            "/// <summary> Generate a shared hook class with the given name from this native delegate. </summary>".Comment();

        var constructor = SyntaxFactory.ConstructorDeclaration(nameof(SharedHookAttribute).Identifier())
            .AddModifiers(SyntaxFactory.Token(SyntaxKind.PublicKeyword))
            .AddParameterListParameters("name".Parameter(SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.StringKeyword))))
            .WithExpressionBody(SyntaxFactory.ArrowExpressionClause(SyntaxFactory.AssignmentExpression(
                SyntaxKind.SimpleAssignmentExpression, "Name".IdentifierName(), "name".IdentifierName())))
            .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));

        var attribute = SyntaxFactory.ClassDeclaration(nameof(SharedHookAttribute).Identifier())
            .AddModifiers(SyntaxFactory.Token(SyntaxKind.InternalKeyword), SyntaxFactory.Token(SyntaxKind.SealedKeyword))
            .AddBaseListTypes(SyntaxFactory.SimpleBaseType(SyntaxFactory.ParseTypeName("global::System.Attribute")))
            .AddMembers(constructor, SyntaxFactory.CreateProperty("Name", "The generated shared hook class name.",
                SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.StringKeyword))))
            .AddAttributeLists(SyntaxFactory.AttributeList(SyntaxFactory.SingletonSeparatedList(embedded)),
                SyntaxFactory.AttributeList(SyntaxFactory.SingletonSeparatedList(generated)),
                SyntaxFactory.AttributeList(SyntaxFactory.SingletonSeparatedList(usage)))
            .WithLeadingTrivia(comment);

        return SyntaxFactory.CompilationUnit().AddMembers(@namespace.AddMembers(attribute)).Normalize();
    }
}
