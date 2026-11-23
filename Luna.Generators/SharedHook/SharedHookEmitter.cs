using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Luna.Generators;

internal sealed class SharedHookEmitter(INamedTypeSymbol wrapper, INamedTypeSymbol native)
{
    private enum MethodMap
    {
        SubscribeBefore    = 0,
        SubscribeAfter     = 1,
        UnsubscribeBefore  = 2,
        UnsubscribeAfter   = 3,
        CheckCompatibility = 4,
    }

    private readonly IMethodSymbol _signature = native.DelegateInvokeMethod!;

    public CompilationUnitSyntax Generate()
    {
        var source = wrapper.WrapInPartialType([
            RefDelegateBefore(),
            RefDelegateAfter(),
            ValueDelegateBefore(),
            ValueDelegateAfter(),
            WrapperConstructor(),
            Subscribe(false, true),
            Subscribe(false, false),
            Subscribe(true,  true),
            Subscribe(true,  false),
            Unsubscribe(false),
            Unsubscribe(true),
            VerifyCompatibility(),
            Owner(),
        ]);
        var declaration = source.DescendantNodes().OfType<ClassDeclarationSyntax>().First(c => c.Identifier.ValueText == wrapper.Name);
        return source.ReplaceNode(declaration,
            declaration.AddBaseListTypes(SyntaxFactory.SimpleBaseType("global::Luna.SharedHookBase".IdentifierName()))).Normalize();
    }

    #region Helpers

    private const string BeforeMap                = "BeforeMap";
    private const string AfterMap                 = "AfterMap";
    private const string BeforeEvent              = "Before";
    private const string AfterEvent               = "After";
    private const string BeforeByRefDelegate      = "BeforeByRefDelegate";
    private const string BeforeByValueDelegate    = "BeforeByValueDelegate";
    private const string AfterByRefDelegate       = "AfterByRefDelegate";
    private const string AfterByValueDelegate     = "AfterByValueDelegate";
    private const string ResultParameter          = "result";
    private const string CustomResultParameter    = "customResult";
    private const string InvokeOriginalParameter  = "invokeOriginal";
    private const string InvokedOriginalParameter = "invokedOriginal";
    private const string DetourName               = "Detour";
    private const string HookName                 = "Hook";
    private const string VerificationName         = "CheckCompatibility";

    private static string SubscribeName(bool after)
        => after ? "SubscribeAfter" : "SubscribeBefore";

    private static string UnsubscribeName(bool after)
        => after ? "UnsubscribeAfter" : "UnsubscribeBefore";

    private static string Map(bool after)
        => after ? AfterMap : BeforeMap;

    private static string Event(bool after)
        => after ? AfterEvent : BeforeEvent;

    private static string Delegate(bool after, bool byRef)
        => byRef ? RefDelegate(after) : ValueDelegate(after);

    private static string RefDelegate(bool after)
        => after ? AfterByRefDelegate : BeforeByRefDelegate;

    private static string ValueDelegate(bool after)
        => after ? AfterByValueDelegate : BeforeByValueDelegate;

    private TypeSyntax ReturnType
        => _signature.ReturnType.GetTypeSyntax();

    private bool IsVoid
        => _signature.ReturnsVoid;

    /// <summary> The trailing type for before-calls that can turn off calling original. </summary>
    private TypeSyntax DecisionType
        => IsVoid ? Bool : SyntaxFactory.NullableType(ReturnType);

    private IEnumerable<ParameterSyntax> NativeParameters(bool byRef)
        => _signature.Parameters.Select<IParameterSymbol, ParameterSyntax>(byRef ? ConvertParameterRef : ConvertParameter);

    private static ParameterSyntax ConvertParameterRef(IParameterSymbol parameter, int index)
        => ConvertParameter(parameter, index).ByRef();

    private static ParameterSyntax ConvertParameter(IParameterSymbol parameter, int index)
        => SyntaxFactory.Parameter($"a{index}".Identifier())
            .WithType(parameter.Type.GetTypeSyntax());

    private static ExpressionSyntax[] Ids(params IReadOnlyCollection<string> names)
        => [.. names.Select(ExpressionSyntax (n) => n.IdentifierName())];

    private static MemberAccessExpressionSyntax Member(ExpressionSyntax target, string name)
        => SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, target, name.IdentifierName());

    private static ArgumentListSyntax Arguments(params ExpressionSyntax[] args)
        => SyntaxFactory.ArgumentList(SyntaxFactory.SeparatedList(args.Select(SyntaxFactory.Argument)));

    private static InvocationExpressionSyntax Call(ExpressionSyntax target, params ExpressionSyntax[] args)
        => SyntaxFactory.InvocationExpression(target, Arguments(args));

    private static ObjectCreationExpressionSyntax New(TypeSyntax type, params ExpressionSyntax[] args)
        => SyntaxFactory.ObjectCreationExpression(type).WithArgumentList(Arguments(args));

    private static ExpressionStatementSyntax Exec(ExpressionSyntax expression)
        => SyntaxFactory.ExpressionStatement(expression);

    private static ExpressionStatementSyntax Assign(ExpressionSyntax target, ExpressionSyntax value)
        => Exec(SyntaxFactory.AssignmentExpression(SyntaxKind.SimpleAssignmentExpression, target, value));

    private static LiteralExpressionSyntax Number(int value)
        => SyntaxFactory.LiteralExpression(SyntaxKind.NumericLiteralExpression, SyntaxFactory.Literal(value));

    private static ExpressionSyntax Dereference(TypeSyntax type, ExpressionSyntax pointer)
        => SyntaxFactory.PrefixUnaryExpression(SyntaxKind.PointerIndirectionExpression,
            SyntaxFactory.ParenthesizedExpression(SyntaxFactory.CastExpression(SyntaxFactory.PointerType(type), pointer)));

    private static ExpressionSyntax Address(string name)
        => SyntaxFactory.CastExpression("nint".IdentifierName(),
            SyntaxFactory.ParenthesizedExpression(SyntaxFactory.PrefixUnaryExpression(SyntaxKind.AddressOfExpression, name.IdentifierName())));

    private static StatementSyntax CheckAlive()
        => Exec(Call(Member("global::System.ObjectDisposedException".IdentifierName(), "ThrowIf"), "IsDisposed".IdentifierName(),
            SyntaxFactory.ThisExpression()));

    private static MethodDeclarationSyntax Method(TypeSyntax ret, string name, IEnumerable<ParameterSyntax> parameters,
        IEnumerable<StatementSyntax> body, params SyntaxKind[] modifiers)
        => SyntaxFactory.MethodDeclaration(ret, name.Identifier())
            .WithModifiers(SyntaxFactory.TokenList(modifiers.Select(SyntaxFactory.Token)))
            .WithParameterList(SyntaxFactory.ParameterList(SyntaxFactory.SeparatedList(parameters)))
            .WithBody(SyntaxFactory.Block(body));

    private static TypeSyntax Void
        => SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.VoidKeyword));

    private static TypeSyntax Bool
        => SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.BoolKeyword));

    private static TypeSyntax Int
        => SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.IntKeyword));

    #endregion

    #region Delegates

    private TypeSyntax IpcAction(bool after)
        => after ? IpcActionAfter() : IpcActionBefore();

    /// <summary> The IPC-passable type for Before-subscribers. </summary>
    /// <remarks> This constructs an action that takes one pointer for each parameter, and one additional one for either the bool that determines whether original is called, or the optional return value. </remarks>
    private TypeSyntax IpcActionBefore()
        => SyntaxFactory.GenericName("global::System.Action".Identifier())
            .WithTypeArgumentList(SyntaxFactory.TypeArgumentList(SyntaxFactory.SeparatedList(
                Enumerable.Repeat<TypeSyntax>("nint".IdentifierName(), _signature.Parameters.Length + 1))));

    /// <summary> The IPC-passable type for After-subscribers. </summary>
    /// <remarks> This constructs an action that takes one pointer for each parameter, one pointer for the return value, if one exists, and a bool that tells whether the original was invoked or not. </remarks>
    private TypeSyntax IpcActionAfter()
        => SyntaxFactory.GenericName("global::System.Action".Identifier())
            .WithTypeArgumentList(SyntaxFactory.TypeArgumentList(SyntaxFactory.SeparatedList(
                Enumerable.Repeat<TypeSyntax>("nint".IdentifierName(), _signature.Parameters.Length + (IsVoid ? 0 : 1)).Append(Bool))));

    /// <summary> The wrapper delegate used to subscribe. </summary>
    /// <remarks> This is the delegate </remarks>
    private DelegateDeclarationSyntax RefDelegateBefore()
    {
        var parameters = NativeParameters(true).ToList();
        parameters.Add((IsVoid ? InvokeOriginalParameter : ResultParameter).Parameter(DecisionType).ByRef());
        return SyntaxFactory.DelegateDeclaration(Void, BeforeByRefDelegate.Identifier())
            .AddModifiers(SyntaxFactory.Token(SyntaxKind.PublicKeyword))
            .WithParameterList(SyntaxFactory.ParameterList(SyntaxFactory.SeparatedList(parameters)));
    }

    private DelegateDeclarationSyntax ValueDelegateBefore()
    {
        var parameters = NativeParameters(false).ToList();
        return SyntaxFactory.DelegateDeclaration(Void, BeforeByValueDelegate.Identifier())
            .AddModifiers(SyntaxFactory.Token(SyntaxKind.PublicKeyword))
            .WithParameterList(SyntaxFactory.ParameterList(SyntaxFactory.SeparatedList(parameters)));
    }

    private DelegateDeclarationSyntax RefDelegateAfter()
    {
        var parameters = NativeParameters(true).ToList();
        if (!IsVoid)
            parameters.Add(ResultParameter.Parameter(ReturnType).ByRef());
        parameters.Add(InvokedOriginalParameter.Parameter(Bool));
        return SyntaxFactory.DelegateDeclaration(Void, AfterByRefDelegate.Identifier())
            .AddModifiers(SyntaxFactory.Token(SyntaxKind.PublicKeyword))
            .WithParameterList(SyntaxFactory.ParameterList(SyntaxFactory.SeparatedList(parameters)));
    }

    private DelegateDeclarationSyntax ValueDelegateAfter()
    {
        var parameters = NativeParameters(false).ToList();
        if (!IsVoid)
            parameters.Add(ResultParameter.Parameter(ReturnType));
        parameters.Add(InvokedOriginalParameter.Parameter(Bool));
        return SyntaxFactory.DelegateDeclaration(Void, AfterByValueDelegate.Identifier())
            .AddModifiers(SyntaxFactory.Token(SyntaxKind.PublicKeyword))
            .WithParameterList(SyntaxFactory.ParameterList(SyntaxFactory.SeparatedList(parameters)));
    }

    #endregion

    #region Detour

    private MethodDeclarationSyntax Detour()
    {
        var statements = new List<StatementSyntax>(6)
        {
            InvokedOriginalParameter.Local(Bool, SyntaxFactory.LiteralExpression(SyntaxKind.TrueLiteralExpression)),
        };
        if (!IsVoid)
        {
            statements.Add(ResultParameter.Local(ReturnType));
            statements.Add(CustomResultParameter.Local(DecisionType, SyntaxFactory.LiteralExpression(SyntaxKind.NullLiteralExpression)));
        }

        var beforeBlock     = SyntaxFactory.ExpressionStatement(InvokeSubscribers(false));
        var beforeStatement = SyntaxFactory.IfStatement(Member(BeforeEvent.IdentifierName(), "HasSubscribers"), beforeBlock);

        var invokeExpression = Call(Member("_native".IdentifierName(), "Original"),
            [.. _signature.Parameters.Select(ExpressionSyntax (_, i) => $"a{i}".IdentifierName())]);
        var invokeBlock = IsVoid
            ? SyntaxFactory.ExpressionStatement(invokeExpression)
            : SyntaxFactory.ExpressionStatement(SyntaxFactory.AssignmentExpression(SyntaxKind.SimpleAssignmentExpression,
                ResultParameter.IdentifierName(), invokeExpression));
        var invokeStatement =
            SyntaxFactory.IfStatement(
                IsVoid
                    ? InvokedOriginalParameter.IdentifierName()
                    : SyntaxFactory.PrefixUnaryExpression(SyntaxKind.LogicalNotExpression,
                        Member(CustomResultParameter.IdentifierName(), "HasValue")),
                invokeBlock);
        if (!IsVoid)
            invokeStatement = invokeStatement.WithElse(SyntaxFactory.ElseClause(
                SyntaxFactory.Block(
                    SyntaxFactory.ExpressionStatement(SyntaxFactory.AssignmentExpression(
                        SyntaxKind.SimpleAssignmentExpression, ResultParameter.IdentifierName(),
                        Member(CustomResultParameter.IdentifierName(), "Value"))),
                    SyntaxFactory.ExpressionStatement(SyntaxFactory.AssignmentExpression(
                        SyntaxKind.SimpleAssignmentExpression, InvokedOriginalParameter.IdentifierName(),
                        SyntaxFactory.LiteralExpression(SyntaxKind.FalseLiteralExpression))))));

        var afterBlock     = SyntaxFactory.ExpressionStatement(InvokeSubscribers(true));
        var afterStatement = SyntaxFactory.IfStatement(Member(AfterEvent.IdentifierName(), "HasSubscribers"), afterBlock);

        statements.Add(beforeStatement);
        statements.Add(invokeStatement);
        statements.Add(afterStatement);
        if (!IsVoid)
            statements.Add(SyntaxFactory.ReturnStatement(ResultParameter.IdentifierName()));

        return Method(ReturnType, DetourName, NativeParameters(false), statements, SyntaxKind.PrivateKeyword, SyntaxKind.UnsafeKeyword);
    }

    private InvocationExpressionSyntax InvokeSubscribers(bool after)
    {
        var args = _signature.Parameters.Select((_, i) => Address($"a{i}")).ToList();
        if (!after)
        {
            if (!IsVoid)
                args.Add(Address(CustomResultParameter));
            else
                args.Add(Address(InvokedOriginalParameter));
        }
        else
        {
            if (!IsVoid)
                args.Add(Address(ResultParameter));

            args.Add(InvokedOriginalParameter.IdentifierName());
        }

        var parameters = SyntaxFactory.ArgumentList(SyntaxFactory.SeparatedList(args.Select(SyntaxFactory.Argument)));
        var invocation = SyntaxFactory.InvocationExpression(Member(Event(after).IdentifierName(), "Invoke"), parameters);
        return invocation;
    }

    #endregion

    #region Subscription

    private MethodDeclarationSyntax Subscribe(bool after, bool byRef)
    {
        const string lambdaName     = "d";
        const string subscriberName = "subscriber";
        const string priorityName   = "priority";
        const string convertedName  = "converted";
        var          map            = Map(after).IdentifierName();
        var          callbackType   = Delegate(after, byRef).IdentifierName();
        var          methodName     = SubscribeName(after);
        var          methodNumber   = (int)(after ? MethodMap.SubscribeAfter : MethodMap.SubscribeBefore);

        var pointerParameters = _signature.Parameters.Select((_, i) => SyntaxFactory.Parameter($"p{i}".Identifier())).ToList();
        if (!after)
        {
            if (IsVoid)
                pointerParameters.Add(SyntaxFactory.Parameter(InvokeOriginalParameter.Identifier()));
            else
                pointerParameters.Add(SyntaxFactory.Parameter(ResultParameter.Identifier()));
        }
        else
        {
            if (!IsVoid)
                pointerParameters.Add(SyntaxFactory.Parameter(ResultParameter.Identifier()));
            pointerParameters.Add(SyntaxFactory.Parameter(InvokedOriginalParameter.Identifier()));
        }

        var callbackArgs = _signature.Parameters.Select((p, i) => CreateArgument($"p{i}", p.Type.GetTypeSyntax(), byRef)).ToList();
        if (!after)
        {
            if (byRef)
            {
                if (IsVoid)
                    callbackArgs.Add(CreateArgument(InvokeOriginalParameter, DecisionType, true));
                else
                    callbackArgs.Add(CreateArgument(ResultParameter, DecisionType, byRef));
            }
        }
        else
        {
            if (!IsVoid)
                callbackArgs.Add(CreateArgument(ResultParameter, ReturnType, byRef));
            callbackArgs.Add(SyntaxFactory.Argument(InvokedOriginalParameter.IdentifierName()));
        }

        var convertedCallback = SyntaxFactory
            .InvocationExpression(
                SyntaxFactory.ParenthesizedExpression(SyntaxFactory.CastExpression(callbackType, lambdaName.IdentifierName())))
            .WithArgumentList(SyntaxFactory.ArgumentList(SyntaxFactory.SeparatedList(callbackArgs)));
        var lambda = SyntaxFactory.ParenthesizedLambdaExpression(SyntaxFactory.ParameterList(SyntaxFactory.SeparatedList(pointerParameters)),
            convertedCallback);
        var factory = SyntaxFactory.SimpleLambdaExpression(SyntaxFactory.Parameter(lambdaName.Identifier()),
            SyntaxFactory.CastExpression(IpcAction(after), SyntaxFactory.ParenthesizedExpression(lambda)));
        ExpressionSyntax value =
            SyntaxFactory.CastExpression(IpcAction(after), Call(Member(map, "GetOrAdd"), subscriberName.IdentifierName(), factory));
        return Method(Void, methodName, [
                SyntaxFactory.Parameter(subscriberName.Identifier()).WithType(callbackType),
                SyntaxFactory.Parameter(priorityName.Identifier()).WithType(Int).WithDefault(SyntaxFactory.EqualsValueClause(Number(0))),
            ],
            [
                CheckAlive(),
                convertedName.Local(IpcAction(after), value),
                Exec(Call(Member("Hook".IdentifierName(), "Invoke"), Number(methodNumber), convertedName.IdentifierName(),
                    priorityName.IdentifierName())),
            ], SyntaxKind.PublicKeyword, SyntaxKind.UnsafeKeyword);

        static ArgumentSyntax CreateArgument(string name, TypeSyntax type, bool byRef)
        {
            var ret = SyntaxFactory.Argument(Dereference(type, name.IdentifierName()));
            return byRef ? ret.WithRefKindKeyword(SyntaxFactory.Token(SyntaxKind.RefKeyword)) : ret;
        }
    }

    private MethodDeclarationSyntax Unsubscribe(bool after)
    {
        const string subscriberName = "subscriber";
        const string convertedName  = "converted";
        var          map            = Map(after);
        var          method         = UnsubscribeName(after);
        var          methodNumber   = (int)(after ? MethodMap.UnsubscribeAfter : MethodMap.UnsubscribeBefore);

        var remove = SyntaxFactory.InvocationExpression(Member(map.IdentifierName(), "TryRemove"))
            .WithArgumentList(SyntaxFactory.ArgumentList(SyntaxFactory.SeparatedList([
                SyntaxFactory.Argument(subscriberName.IdentifierName()), SyntaxFactory
                    .Argument(SyntaxFactory.DeclarationExpression("var".IdentifierName(),
                        SyntaxFactory.SingleVariableDesignation(convertedName.Identifier())))
                    .WithRefOrOutKeyword(SyntaxFactory.Token(SyntaxKind.OutKeyword)),
            ])));
        return Method(Void, method, [SyntaxFactory.Parameter(subscriberName.Identifier()).WithType("global::System.Delegate".IdentifierName())],
        [
            CheckAlive(),
            SyntaxFactory.IfStatement(remove,
                Exec(Call(Member(HookName.IdentifierName(), "Invoke"), Number(methodNumber),
                    SyntaxFactory.CastExpression(IpcAction(after), convertedName.IdentifierName())))),
        ], SyntaxKind.PublicKeyword);
    }

    #endregion

    #region HookOwner

    private ClassDeclarationSyntax Owner()
    {
        var nativeType = native.GetTypeSyntax();
        var hookType   = SyntaxFactory.GenericName("global::Dalamud.Hooking.Hook".Identifier()).AddTypeArgumentListArguments(nativeType);
        var field = SyntaxFactory
            .FieldDeclaration(SyntaxFactory.VariableDeclaration(hookType).AddVariables(SyntaxFactory.VariableDeclarator("_native")))
            .AddModifiers(SyntaxFactory.Token(SyntaxKind.PrivateKeyword), SyntaxFactory.Token(SyntaxKind.ReadOnlyKeyword));
        var create = SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, "hookData".IdentifierName(),
            SyntaxFactory.GenericName("CreateHook").AddTypeArgumentListArguments(nativeType));
        var ctor = SyntaxFactory.ConstructorDeclaration("Owner").AddModifiers(SyntaxFactory.Token(SyntaxKind.PublicKeyword))
            .WithParameterList(SyntaxFactory.ParameterList(SyntaxFactory.SeparatedList(ConstructorParameters(true))))
            .WithInitializer(SyntaxFactory.ConstructorInitializer(SyntaxKind.BaseConstructorInitializer,
                Arguments(Ids("log", "interop", "version", "hookData"))))
            .WithBody(SyntaxFactory.Block(
                Assign("_native".IdentifierName(), Call(create, "interop".IdentifierName(), "Detour".IdentifierName())),
                SyntaxFactory.TryStatement(
                    SyntaxFactory.Block(Exec(Call(Member("_native".IdentifierName(), "Enable")))), SyntaxFactory.SingletonList(SyntaxFactory
                        .CatchClause()
                        .WithBlock(SyntaxFactory.Block(
                            Exec(Call(Member("_native".IdentifierName(), "Dispose"))), SyntaxFactory.ThrowStatement()))), null)));
        var dispose = Method(Void, "Dispose", [SyntaxFactory.Parameter("disposing".Identifier()).WithType(Bool)],
            [
                Exec(Call(Member("_native".IdentifierName(),     "Dispose"))),
                Exec(Call(Member(SyntaxFactory.BaseExpression(), "Dispose"), "disposing".IdentifierName())),
            ],
            SyntaxKind.ProtectedKeyword, SyntaxKind.OverrideKeyword);
        return SyntaxFactory.ClassDeclaration("Owner")
            .AddModifiers(SyntaxFactory.Token(SyntaxKind.PrivateKeyword), SyntaxFactory.Token(SyntaxKind.SealedKeyword))
            .AddBaseListTypes(SyntaxFactory.SimpleBaseType(SyntaxFactory.GenericName("global::Luna.SharedHookSubscriptions".Identifier())
                .AddTypeArgumentListArguments(IpcAction(false), IpcAction(true))))
            .AddMembers(field, ctor, Detour(), dispose, CheckCompatibility());
    }

    #endregion

    #region Construction

    private static ParameterSyntax[] ConstructorParameters(bool owner)
    {
        return owner
            ?
            [
                P("global::Luna.LunaLogger",                              "log"),
                P("global::Dalamud.Plugin.Services.IGameInteropProvider", "interop"),
                P("global::System.Version",                               "version"),
                P("global::Luna.HookResolveData",                         "hookData"),
            ]
            :
            [
                P("global::Luna.LunaLogger",                              "log"),
                P("global::Dalamud.Plugin.Services.IGameInteropProvider", "interop"),
                P("global::Dalamud.Plugin.IDalamudPluginInterface",       "plugin"),
                P("global::System.Version",                               "version"),
                P("string",                                               "tag"),
                P("global::Luna.HookResolveData",                         "hookData"),
            ];

        static ParameterSyntax P(string type, string name)
        {
            return SyntaxFactory.Parameter(name.Identifier()).WithType(type.IdentifierName());
        }
    }

    private ConstructorDeclarationSyntax WrapperConstructor()
    {
        var factory = SyntaxFactory.ParenthesizedLambdaExpression()
            .WithExpressionBody(New("Owner".IdentifierName(), Ids("log", "interop", "version", "hookData")));
        var getData = SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, "plugin".IdentifierName(),
            SyntaxFactory.GenericName("GetOrCreateData")
                .AddTypeArgumentListArguments("global::Dalamud.Plugin.Ipc.IIdDataShareAdapter".IdentifierName()));
        return SyntaxFactory.ConstructorDeclaration(wrapper.Name.Identifier()).AddModifiers(SyntaxFactory.Token(SyntaxKind.PublicKeyword))
            .WithParameterList(SyntaxFactory.ParameterList(SyntaxFactory.SeparatedList(ConstructorParameters(false))))
            .WithInitializer(SyntaxFactory.ConstructorInitializer(SyntaxKind.BaseConstructorInitializer,
                Arguments("plugin".IdentifierName(),
                    SyntaxFactory.BinaryExpression(SyntaxKind.AddExpression,
                        SyntaxFactory.BinaryExpression(SyntaxKind.AddExpression, "tag".IdentifierName(), ".".Literal()),
                        "version".IdentifierName()))))
            .WithBody(SyntaxFactory.Block(Assign("Hook".IdentifierName(), Call(getData, "Tag".IdentifierName(), factory))));
    }

    #endregion

    #region Verification

    private MethodDeclarationSyntax VerifyCompatibility()
        => Method(Void, VerificationName, [],
        [
            CheckAlive(),
            CompatibilitySizes(),
            Exec(Call(Member(HookName.IdentifierName(), "Invoke"), Number((int)MethodMap.CheckCompatibility),
                "sizes".IdentifierName())),
        ], SyntaxKind.PrivateKeyword, SyntaxKind.UnsafeKeyword);

    private MethodDeclarationSyntax CheckCompatibility()
    {
        var sizes = "sizes".IdentifierName();
        var expected = CompatibilitySizeExpressions().ToArray();
        var statements = new List<StatementSyntax>
        {
            CheckAlive(),
            SyntaxFactory.IfStatement(
                SyntaxFactory.BinaryExpression(SyntaxKind.NotEqualsExpression, Member(sizes, "Length"), Number(expected.Length)),
                CompatibilityFailure($"Shared hook signature must contain a return size and {_signature.Parameters.Length} argument sizes.")),
        };
        for (var i = 0; i < expected.Length; ++i)
        {
            var actual = SyntaxFactory.ElementAccessExpression(sizes)
                .WithArgumentList(SyntaxFactory.BracketedArgumentList(
                    SyntaxFactory.SingletonSeparatedList(SyntaxFactory.Argument(Number(i)))));
            statements.Add(SyntaxFactory.IfStatement(
                SyntaxFactory.BinaryExpression(SyntaxKind.NotEqualsExpression, actual, expected[i]),
                CompatibilityFailure(i is 0 ? "Shared hook return size does not match the owner."
                    : $"Shared hook argument {i - 1} size does not match the owner.")));
        }

        return Method(Void, "CheckCompatibility", ["sizes".Parameter(CompatibilitySpanType())], statements,
            SyntaxKind.PrivateKeyword, SyntaxKind.UnsafeKeyword);
    }

    private static TypeSyntax CompatibilitySpanType()
        => SyntaxFactory.GenericName("global::System.ReadOnlySpan".Identifier()).AddTypeArgumentListArguments(Int);

    private IEnumerable<ExpressionSyntax> CompatibilitySizeExpressions()
    {
        yield return IsVoid ? Number(0) : SyntaxFactory.SizeOfExpression(ReturnType);
        foreach (var parameter in _signature.Parameters)
            yield return SyntaxFactory.SizeOfExpression(parameter.Type.GetTypeSyntax());
    }

    private LocalDeclarationStatementSyntax CompatibilitySizes()
    {
        var arrayType = SyntaxFactory.ArrayType(Int).AddRankSpecifiers(SyntaxFactory.ArrayRankSpecifier(
            SyntaxFactory.SingletonSeparatedList<ExpressionSyntax>(SyntaxFactory.OmittedArraySizeExpression())));
        var allocation = SyntaxFactory.StackAllocArrayCreationExpression(arrayType)
            .WithInitializer(SyntaxFactory.InitializerExpression(SyntaxKind.ArrayInitializerExpression,
                SyntaxFactory.SeparatedList(CompatibilitySizeExpressions())));
        return "sizes".Local(CompatibilitySpanType(), allocation);
    }

    private static ThrowStatementSyntax CompatibilityFailure(string message)
        => SyntaxFactory.ThrowStatement(New("global::System.ArgumentException".IdentifierName(), message.Literal()));

    #endregion
}
