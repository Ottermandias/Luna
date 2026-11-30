using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SF = Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Luna.Generators;

internal sealed class SharedHookEmitter(string name, INamedTypeSymbol native)
{
    internal enum MethodMap
    {
        SubscribeBefore    = 0,
        SubscribeAfter     = 1,
        UnsubscribeBefore  = 2,
        UnsubscribeAfter   = 3,
        CheckCompatibility = 4,
        Address            = 5,
        Invoke             = 6,
        InvokeOriginal     = 7,
    }

    private readonly IMethodSymbol _signature = native.DelegateInvokeMethod!;

    public CompilationUnitSyntax Generate()
    {
        var original = (DelegateDeclarationSyntax)native.DeclaringSyntaxReferences[0].GetSyntax();
        var declaration = SF.ClassDeclaration(name.Identifier())
            .WithModifiers(SF.TokenList(original.Modifiers.Where(m => m.IsKind(SyntaxKind.PublicKeyword)
             || m.IsKind(SyntaxKind.InternalKeyword)
             || m.IsKind(SyntaxKind.PrivateKeyword)
             || m.IsKind(SyntaxKind.ProtectedKeyword))))
            .AddModifiers(SF.Token(SyntaxKind.SealedKeyword))
            .AddBaseListTypes(SF.SimpleBaseType("global::Luna.SharedHookBase".IdentifierName()))
            .AddMembers([
                RefDelegateBefore(),
                RefDelegateAfter(),
                ValueDelegateBefore(),
                ValueDelegateAfter(),
                WrapperConstructor(),
                SF.FieldDeclaration(SF.VariableDeclaration(Bool).AddVariables(SF.VariableDeclarator(CanInvokeName)))
                    .AddModifiers(SF.Token(SyntaxKind.PublicKeyword), SF.Token(SyntaxKind.ReadOnlyKeyword)),
                WrapperAddress(),
                WrapperInvoke(false),
                WrapperInvoke(true),
                Subscribe(false, true),
                Subscribe(false, false),
                Subscribe(true,  true),
                Subscribe(true,  false),
                Unsubscribe(false),
                Unsubscribe(true),
                VerifyCompatibility(),
                Adapter(),
            ]);
        if (_signature.ReturnType is IPointerTypeSymbol || _signature.Parameters.Any(p => p.Type is IPointerTypeSymbol))
            declaration = declaration.AddModifiers(SF.Token(SyntaxKind.UnsafeKeyword));

        if (native.ContainingType is { } containing)
            return containing.WrapInPartialType([declaration]);

        var root     = (CompilationUnitSyntax)original.SyntaxTree.GetRoot();
        var replaced = root.ReplaceNode(original, declaration);
        var attached = replaced.DescendantNodes().OfType<ClassDeclarationSyntax>()
            .First(c => c.Identifier.ValueText == name);
        return attached.WrapInContainingNamespaces([declaration], root).PrepareGeneratedSource().Normalize();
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
    private const string AdapterType              = "HookAdapter";
    private const string CanInvokeName            = "CanInvoke";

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
    {
        get
        {
            if (IsVoid)
                return Bool;
            if (_signature.ReturnType is not IPointerTypeSymbol pointer)
                return SF.NullableType(ReturnType);

            var generic = SF.GenericName("global::Luna.OptionalPointer".Identifier());
            if (pointer.PointedAtType.SpecialType is SpecialType.System_Void)
                return generic.AddTypeArgumentListArguments(SF.PredefinedType(SF.Token(SyntaxKind.ByteKeyword)));

            if (pointer.PointedAtType is IPointerTypeSymbol or IFunctionPointerTypeSymbol)
                return generic.AddTypeArgumentListArguments("nint".IdentifierName());

            return generic.AddTypeArgumentListArguments(pointer.PointedAtType.GetTypeSyntax());
        }
    }

    private IEnumerable<ParameterSyntax> NativeParameters(bool byRef)
        => _signature.Parameters.Select<IParameterSymbol, ParameterSyntax>(byRef ? ConvertParameterRef : ConvertParameter);

    private static ParameterSyntax ConvertParameterRef(IParameterSymbol parameter, int index)
        => ConvertParameter(parameter, index).ByRef();

    private static ParameterSyntax ConvertParameter(IParameterSymbol parameter, int index)
        => SF.Parameter($"a{index}".Identifier())
            .WithType(parameter.Type.GetTypeSyntax());

    private static ExpressionSyntax[] Ids(params IReadOnlyCollection<string> names)
        => [.. names.Select(ExpressionSyntax (n) => n.IdentifierName())];

    private static MemberAccessExpressionSyntax Member(ExpressionSyntax target, string name)
        => SF.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, target, name.IdentifierName());

    private static ArgumentListSyntax Arguments(params ExpressionSyntax[] args)
        => SF.ArgumentList(SF.SeparatedList(args.Select(SF.Argument)));

    private static InvocationExpressionSyntax Call(ExpressionSyntax target, params ExpressionSyntax[] args)
        => SF.InvocationExpression(target, Arguments(args));

    private static ObjectCreationExpressionSyntax New(TypeSyntax type, params ExpressionSyntax[] args)
        => SF.ObjectCreationExpression(type).WithArgumentList(Arguments(args));

    private static ExpressionStatementSyntax Exec(ExpressionSyntax expression)
        => SF.ExpressionStatement(expression);

    private static ExpressionStatementSyntax Assign(ExpressionSyntax target, ExpressionSyntax value)
        => Exec(SF.AssignmentExpression(SyntaxKind.SimpleAssignmentExpression, target, value));

    private static LiteralExpressionSyntax Number(int value)
        => SF.LiteralExpression(SyntaxKind.NumericLiteralExpression, SF.Literal(value));

    private static ExpressionSyntax Dereference(TypeSyntax type, ExpressionSyntax pointer)
        => SF.PrefixUnaryExpression(SyntaxKind.PointerIndirectionExpression,
            SF.ParenthesizedExpression(SF.CastExpression(SF.PointerType(type), pointer)));

    private static ExpressionSyntax Address(string name)
        => SF.CastExpression("nint".IdentifierName(),
            SF.ParenthesizedExpression(SF.PrefixUnaryExpression(SyntaxKind.AddressOfExpression, name.IdentifierName())));

    private static StatementSyntax CheckAlive()
        => Exec(Call(Member("global::System.ObjectDisposedException".IdentifierName(), "ThrowIf"), "IsDisposed".IdentifierName(),
            SF.ThisExpression()));

    private static MethodDeclarationSyntax Method(TypeSyntax ret, string name, IEnumerable<ParameterSyntax> parameters,
        IEnumerable<StatementSyntax> body, params SyntaxKind[] modifiers)
        => SF.MethodDeclaration(ret, name.Identifier())
            .WithModifiers(SF.TokenList(modifiers.Select(SF.Token)))
            .WithParameterList(SF.ParameterList(SF.SeparatedList(parameters)))
            .WithBody(SF.Block(body));

    private static TypeSyntax Void
        => SF.PredefinedType(SF.Token(SyntaxKind.VoidKeyword));

    private static TypeSyntax Bool
        => SF.PredefinedType(SF.Token(SyntaxKind.BoolKeyword));

    private static TypeSyntax Int
        => SF.PredefinedType(SF.Token(SyntaxKind.IntKeyword));

    #endregion

    #region Delegates

    private TypeSyntax IpcAction(bool after)
        => after ? IpcActionAfter() : IpcActionBefore();

    /// <summary> The IPC-passable type for Before-subscribers. </summary>
    /// <remarks> This constructs an action that takes one pointer for each parameter, and one additional one for either the bool that determines whether original is called, or the optional return value. </remarks>
    private TypeSyntax IpcActionBefore()
        => SF.GenericName("global::System.Action".Identifier())
            .WithTypeArgumentList(SF.TypeArgumentList(SF.SeparatedList(
                Enumerable.Repeat<TypeSyntax>("nint".IdentifierName(), _signature.Parameters.Length + (IsVoid ? 1 : 2)))));

    /// <summary> The IPC-passable type for After-subscribers. </summary>
    /// <remarks> This constructs an action that takes one pointer for each parameter, one pointer for the return value, if one exists, and a bool that tells whether the original was invoked or not. </remarks>
    private TypeSyntax IpcActionAfter()
        => SF.GenericName("global::System.Action".Identifier())
            .WithTypeArgumentList(SF.TypeArgumentList(SF.SeparatedList(
                Enumerable.Repeat<TypeSyntax>("nint".IdentifierName(), _signature.Parameters.Length + (IsVoid ? 0 : 1)).Append(Bool))));

    /// <summary> The wrapper delegate used to subscribe. </summary>
    /// <remarks> This is the delegate </remarks>
    private DelegateDeclarationSyntax RefDelegateBefore()
    {
        var parameters = NativeParameters(true).ToList();
        parameters.Add((IsVoid ? InvokeOriginalParameter : ResultParameter).Parameter(DecisionType).ByRef());
        return SF.DelegateDeclaration(Void, BeforeByRefDelegate.Identifier())
            .AddModifiers(SF.Token(SyntaxKind.PublicKeyword))
            .WithParameterList(SF.ParameterList(SF.SeparatedList(parameters)));
    }

    private DelegateDeclarationSyntax ValueDelegateBefore()
    {
        var parameters = NativeParameters(false).ToList();
        return SF.DelegateDeclaration(Void, BeforeByValueDelegate.Identifier())
            .AddModifiers(SF.Token(SyntaxKind.PublicKeyword))
            .WithParameterList(SF.ParameterList(SF.SeparatedList(parameters)));
    }

    private DelegateDeclarationSyntax RefDelegateAfter()
    {
        var parameters = NativeParameters(true).ToList();
        if (!IsVoid)
            parameters.Add(ResultParameter.Parameter(ReturnType).ByRef());
        parameters.Add(InvokedOriginalParameter.Parameter(Bool));
        return SF.DelegateDeclaration(Void, AfterByRefDelegate.Identifier())
            .AddModifiers(SF.Token(SyntaxKind.PublicKeyword))
            .WithParameterList(SF.ParameterList(SF.SeparatedList(parameters)));
    }

    private DelegateDeclarationSyntax ValueDelegateAfter()
    {
        var parameters = NativeParameters(false).ToList();
        if (!IsVoid)
            parameters.Add(ResultParameter.Parameter(ReturnType));
        parameters.Add(InvokedOriginalParameter.Parameter(Bool));
        return SF.DelegateDeclaration(Void, AfterByValueDelegate.Identifier())
            .AddModifiers(SF.Token(SyntaxKind.PublicKeyword))
            .WithParameterList(SF.ParameterList(SF.SeparatedList(parameters)));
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

        var pointerParameters = _signature.Parameters.Select((_, i) => SF.Parameter($"p{i}".Identifier())).ToList();
        if (!IsVoid)
            pointerParameters.Add(SF.Parameter(ResultParameter.Identifier()));

        if (after)
            pointerParameters.Add(SF.Parameter(InvokedOriginalParameter.Identifier()));
        else
            pointerParameters.Add(SF.Parameter(InvokeOriginalParameter.Identifier()));

        var callbackArgs = _signature.Parameters.Select((p, i) => CreateArgument($"p{i}", p.Type.GetTypeSyntax(), byRef)).ToList();
        if (!after)
        {
            if (byRef)
            {
                if (IsVoid)
                    callbackArgs.Add(CreateArgument(InvokeOriginalParameter, DecisionType, true));
                else
                    callbackArgs.Add(SF.Argument(CustomResultParameter.IdentifierName()).WithRefKindKeyword(SF.Token(SyntaxKind.RefKeyword)));
            }
        }
        else
        {
            if (!IsVoid)
                callbackArgs.Add(CreateArgument(ResultParameter, ReturnType, byRef));
            callbackArgs.Add(SF.Argument(InvokedOriginalParameter.IdentifierName()));
        }

        var convertedCallback = SF
            .InvocationExpression(
                SF.ParenthesizedExpression(SF.CastExpression(callbackType, lambdaName.IdentifierName())))
            .WithArgumentList(SF.ArgumentList(SF.SeparatedList(callbackArgs)));
        var lambda = SF.ParenthesizedLambdaExpression(SF.ParameterList(SF.SeparatedList(pointerParameters)),
            convertedCallback);
        if (!after && byRef && !IsVoid)
        {
            var flag    = Dereference(Bool,       InvokeOriginalParameter.IdentifierName());
            var storage = Dereference(ReturnType, ResultParameter.IdentifierName());
            ExpressionSyntax present = _signature.ReturnType is IPointerTypeSymbol
                ? New(DecisionType, SF.CastExpression(SF.PointerType(Void), storage))
                : SF.CastExpression(DecisionType, storage);

            var              optional      = CustomResultParameter.IdentifierName();
            ExpressionSyntax overrideValue = Member(optional, "Value");

            if (_signature.ReturnType is IPointerTypeSymbol)
                overrideValue = SF.CastExpression(ReturnType, overrideValue);

            lambda = lambda.WithExpressionBody(null).WithBlock(SF.Block(
                CustomResultParameter.Local(DecisionType, SF.ConditionalExpression(flag, SF.DefaultExpression(DecisionType), present)),
                SF.TryStatement(SF.Block(Exec(convertedCallback)), default,
                    SF.FinallyClause(SF.Block(
                        SF.IfStatement(Member(optional, "HasValue"), Assign(storage, overrideValue)),
                        Assign(flag, SF.PrefixUnaryExpression(SyntaxKind.LogicalNotExpression, Member(optional, "HasValue"))))))));
        }

        var factory = SF.SimpleLambdaExpression(SF.Parameter(lambdaName.Identifier()),
            SF.CastExpression(IpcAction(after), SF.ParenthesizedExpression(lambda)));
        ExpressionSyntax value =
            SF.CastExpression(IpcAction(after), Call(Member(map, "GetOrAdd"), subscriberName.IdentifierName(), factory));
        return Method(Void, methodName, [
                SF.Parameter(subscriberName.Identifier()).WithType(callbackType),
                SF.Parameter(priorityName.Identifier()).WithType(Int).WithDefault(SF.EqualsValueClause(Number(0))),
            ],
            [
                CheckAlive(),
                convertedName.Local(IpcAction(after), value),
                Exec(Call(Member(SF.PostfixUnaryExpression(SyntaxKind.SuppressNullableWarningExpression, HookName.IdentifierName()), "Invoke"),
                    Number(methodNumber), convertedName.IdentifierName(),
                    priorityName.IdentifierName())),
            ], SyntaxKind.PublicKeyword, SyntaxKind.UnsafeKeyword);

        static ArgumentSyntax CreateArgument(string name, TypeSyntax type, bool byRef)
        {
            var ret = SF.Argument(Dereference(type, name.IdentifierName()));
            return byRef ? ret.WithRefKindKeyword(SF.Token(SyntaxKind.RefKeyword)) : ret;
        }
    }

    private MethodDeclarationSyntax Unsubscribe(bool after)
    {
        const string subscriberName = "subscriber";
        const string convertedName  = "converted";
        var          map            = Map(after);
        var          method         = UnsubscribeName(after);
        var          methodNumber   = (int)(after ? MethodMap.UnsubscribeAfter : MethodMap.UnsubscribeBefore);

        var remove = SF.InvocationExpression(Member(map.IdentifierName(), "TryRemove"))
            .WithArgumentList(SF.ArgumentList(SF.SeparatedList([
                SF.Argument(subscriberName.IdentifierName()), SF
                    .Argument(SF.DeclarationExpression("var".IdentifierName(),
                        SF.SingleVariableDesignation(convertedName.Identifier())))
                    .WithRefOrOutKeyword(SF.Token(SyntaxKind.OutKeyword)),
            ])));
        return Method(Void, method, [SF.Parameter(subscriberName.Identifier()).WithType("global::System.Delegate".IdentifierName())],
        [
            CheckAlive(),
            SF.IfStatement(remove,
                Exec(Call(Member(SF.PostfixUnaryExpression(SyntaxKind.SuppressNullableWarningExpression, HookName.IdentifierName()), "Invoke"),
                    Number(methodNumber),
                    SF.CastExpression(IpcAction(after), convertedName.IdentifierName())))),
        ], SyntaxKind.PublicKeyword, SyntaxKind.OverrideKeyword);
    }

    #endregion

    #region Adapter

    private TypeSyntax[] HookEventArguments(bool after)
        => ((GenericNameSyntax)IpcAction(after)).TypeArgumentList.Arguments.ToArray();

    private TypeSyntax HookEventType(bool after)
        => SF.GenericName("global::Luna.ActionEvent".Identifier())
            .AddTypeArgumentListArguments([.. HookEventArguments(after), Int]);

    private FieldDeclarationSyntax HookEventField(bool after)
        => SF.FieldDeclaration(SF.VariableDeclaration(HookEventType(after))
                .AddVariables(SF.VariableDeclarator(Event(after))))
            .AddModifiers(SF.Token(SyntaxKind.PrivateKeyword), SF.Token(SyntaxKind.ReadOnlyKeyword));

    private ExpressionSyntax CreateHookEvent(bool after)
        => New(HookEventType(after),
            SF.InterpolatedStringExpression(SF.Token(SyntaxKind.InterpolatedStringStartToken))
                .AddContents(
                    SF.Interpolation(Member("HookData".IdentifierName(), "Name")),
                    SF.InterpolatedStringText(SF.Token(default, SyntaxKind.InterpolatedStringTextToken,
                        $".{Event(after)}", $".{Event(after)}", default))),
            "log".IdentifierName());

    /// <summary> Describe hook operations for the same dispatcher builder used by AdapterMethod. </summary>
    private MethodDeclarationSyntax AdapterDispatch(bool subscribe)
    {
        var entries = new List<DataAdapterMethodEntry>();
        if (subscribe)
        {
            entries.Add(new DataAdapterMethodEntry((int)MethodMap.SubscribeBefore,
                Member(Event(false).IdentifierName(), "Subscribe"), [IpcAction(false), Int]));
            entries.Add(new DataAdapterMethodEntry((int)MethodMap.SubscribeAfter,
                Member(Event(true).IdentifierName(), "Subscribe"), [IpcAction(true), Int]));
        }
        else
        {
            entries.Add(new DataAdapterMethodEntry((int)MethodMap.UnsubscribeBefore,
                Member(Event(false).IdentifierName(), "Unsubscribe"), [IpcAction(false)]));
            entries.Add(new DataAdapterMethodEntry((int)MethodMap.UnsubscribeAfter,
                Member(Event(true).IdentifierName(), "Unsubscribe"), [IpcAction(true)]));
            entries.Add(new DataAdapterMethodEntry((int)MethodMap.Invoke,
                "DispatchInvoke".IdentifierName(), [InvocationSpanType()]));
            entries.Add(new DataAdapterMethodEntry((int)MethodMap.InvokeOriginal,
                "DispatchInvokeOriginal".IdentifierName(), [InvocationSpanType()]));
        }

        return DataAdapterGenerator.GenerateDispatcher(subscribe ? 2 : 1, false, entries, (ExpressionStatementSyntax)CheckAlive());
    }

    private static MethodDeclarationSyntax AdapterAddress()
        => DataAdapterGenerator.GenerateDispatcher(0, true,
        [
            new DataAdapterMethodEntry(Member("_native".IdentifierName(), "Address"), MethodKind.PropertyGet,
                false, [], "nint".IdentifierName(), false, null, (int)MethodMap.Address,
                false, false, null, null, null, null),
        ], (ExpressionStatementSyntax)CheckAlive());

    private static MethodDeclarationSyntax AdapterCompatibility()
        => DataAdapterGenerator.GenerateDispatcher(1, true,
        [
            new DataAdapterMethodEntry("CheckCompatibility".IdentifierName(), MethodKind.Ordinary,
                false, [(CompatibilitySpanType(), false)], Bool, false, null, (int)MethodMap.CheckCompatibility,
                false, true, null, null, null, null),
        ], (ExpressionStatementSyntax)CheckAlive());

    private ClassDeclarationSyntax Adapter()
    {
        // the hook member
        var nativeType = native.GetTypeSyntax();
        var hookType   = SF.GenericName("global::Dalamud.Hooking.Hook".Identifier()).AddTypeArgumentListArguments(nativeType);
        var field = SF.FieldDeclaration(SF.VariableDeclaration(hookType).AddVariables(SF.VariableDeclarator("_native")))
            .AddModifiers(SF.Token(SyntaxKind.PrivateKeyword), SF.Token(SyntaxKind.ReadOnlyKeyword));

        // the constructor
        var create = SF.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, "hookData".IdentifierName(),
            SF.GenericName("CreateHook").AddTypeArgumentListArguments(nativeType));
        var ctor = SF.ConstructorDeclaration(AdapterType).AddModifiers(SF.Token(SyntaxKind.PublicKeyword))
            .WithParameterList(SF.ParameterList(SF.SeparatedList(AdapterParameters())))
            .WithInitializer(SF.ConstructorInitializer(SyntaxKind.BaseConstructorInitializer,
                Arguments(Ids("log", "interop", "version", "hookData"))))
            .WithBody(SF.Block(
                Assign(BeforeEvent.IdentifierName(), CreateHookEvent(false)),
                Assign(AfterEvent.IdentifierName(),  CreateHookEvent(true)),
                Assign("_native".IdentifierName(),   Call(create, "interop".IdentifierName(), "Detour".IdentifierName())),
                SF.TryStatement(
                    SF.Block(Exec(Call(Member("_native".IdentifierName(), "Enable")))), SF.SingletonList(SF
                        .CatchClause()
                        .WithBlock(SF.Block(
                            Exec(Call(Member("_native".IdentifierName(), "Dispose"))), SF.ThrowStatement()))), null)));

        // the dispose method
        var dispose = Method(Void, "Dispose", [SF.Parameter("disposing".Identifier()).WithType(Bool)],
            [
                Exec(Call(Member("_native".IdentifierName(),   "Dispose"))),
                Exec(Call(Member(BeforeEvent.IdentifierName(), "Dispose"))),
                Exec(Call(Member(AfterEvent.IdentifierName(),  "Dispose"))),
                Exec(Call(Member(SF.BaseExpression(),          "Dispose"), "disposing".IdentifierName())),
            ],
            SyntaxKind.ProtectedKeyword, SyntaxKind.OverrideKeyword);

        return SF.ClassDeclaration(AdapterType)
            .AddModifiers(SF.Token(SyntaxKind.PrivateKeyword), SF.Token(SyntaxKind.SealedKeyword))
            .AddBaseListTypes(SF.SimpleBaseType("global::Luna.SharedHookDataShare".IdentifierName()))
            .AddBaseListTypes(SF.SimpleBaseType("global::Dalamud.Plugin.Ipc.IIdDataShareAdapter".IdentifierName()))
            .AddMembers(field,          HookEventField(false), HookEventField(true), ctor, Detour(), dispose, CheckCompatibility(),
                AdapterDispatch(false), AdapterDispatch(true),
                AdapterAddress(), AdapterCompatibility(), AdapterInvocation(MethodMap.Invoke), AdapterInvocation(MethodMap.InvokeOriginal));
    }

    private MethodDeclarationSyntax Detour()
    {
        var statements = new List<StatementSyntax>(6)
        {
            InvokedOriginalParameter.Local(Bool, SF.LiteralExpression(SyntaxKind.TrueLiteralExpression)),
        };
        if (!IsVoid)
            statements.Add(ResultParameter.Local(ReturnType, SF.DefaultExpression(ReturnType)));

        var beforeBlock = SF.ExpressionStatement(InvokeSubscribers(false));
        var afterBlock  = SF.ExpressionStatement(InvokeSubscribers(true));

        var invokeExpression = Call(Member("_native".IdentifierName(), "Original"),
            [.. _signature.Parameters.Select(ExpressionSyntax (_, i) => $"a{i}".IdentifierName())]);
        var invokeBlock = IsVoid
            ? SF.ExpressionStatement(invokeExpression)
            : SF.ExpressionStatement(SF.AssignmentExpression(SyntaxKind.SimpleAssignmentExpression,
                ResultParameter.IdentifierName(), invokeExpression));
        var invokeStatement = SF.IfStatement(InvokedOriginalParameter.IdentifierName(), invokeBlock);

        statements.Add(beforeBlock);
        statements.Add(invokeStatement);
        statements.Add(afterBlock);
        if (!IsVoid)
            statements.Add(SF.ReturnStatement(ResultParameter.IdentifierName()));

        return Method(ReturnType, DetourName, NativeParameters(false), statements, SyntaxKind.PrivateKeyword, SyntaxKind.UnsafeKeyword);
    }

    private InvocationExpressionSyntax InvokeSubscribers(bool after)
    {
        var args = _signature.Parameters.Select((_, i) => Address($"a{i}")).ToList();
        if (!after)
        {
            if (!IsVoid)
                args.Add(Address(ResultParameter));
            args.Add(Address(InvokedOriginalParameter));
        }
        else
        {
            if (!IsVoid)
                args.Add(Address(ResultParameter));

            args.Add(InvokedOriginalParameter.IdentifierName());
        }

        var parameters = Arguments(args.ToArray());
        var invocation = SF.InvocationExpression(Member(Event(after).IdentifierName(), "Invoke"), parameters);
        return invocation;
    }

    private static IEnumerable<ParameterSyntax> AdapterParameters()
        =>
        [
            "log".Parameter("global::Luna.LunaLogger"),
            "interop".Parameter("global::Dalamud.Plugin.Services.IGameInteropProvider"),
            "version".Parameter("global::System.Version"),
            "hookData".Parameter("global::Luna.HookResolveData"),
        ];

    #endregion

    #region Wrapper

    private static TypeSyntax InvocationSpanType()
        => SF.GenericName("global::System.ReadOnlySpan".Identifier()).AddTypeArgumentListArguments("nint".IdentifierName());

    private MethodDeclarationSyntax AdapterInvocation(MethodMap operation)
    {
        ExpressionSyntax Slot(int index)
        {
            return SF.ElementAccessExpression("args".IdentifierName())
                .WithArgumentList(SF.BracketedArgumentList(SF.SingletonSeparatedList(SF.Argument(Number(index)))));
        }

        var value = Call(operation is MethodMap.Invoke ? DetourName.IdentifierName() : Member("_native".IdentifierName(), "Original"),
            [.. _signature.Parameters.Select((p, i) => Dereference(p.Type.GetTypeSyntax(), Slot(i + 1)))]);
        var statement  = IsVoid ? Exec(value) : Assign(Dereference(ReturnType, Slot(0)), value);
        return Method(Void, $"Dispatch{operation}",    ["args".Parameter(InvocationSpanType())],
            [statement],     SyntaxKind.PrivateKeyword, SyntaxKind.UnsafeKeyword);
    }

    private StatementSyntax DispatchInvocation(MethodMap operation, IEnumerable<ExpressionSyntax> addresses)
    {
        var arrayType = SF.ArrayType("nint".IdentifierName()).AddRankSpecifiers(SF.ArrayRankSpecifier(
            SF.SingletonSeparatedList<ExpressionSyntax>(SF.OmittedArraySizeExpression())));
        var allocation = SF.StackAllocArrayCreationExpression(arrayType)
            .WithInitializer(SF.InitializerExpression(SyntaxKind.ArrayInitializerExpression, SF.SeparatedList(addresses)));
        return Exec(Call(Member(SF.PostfixUnaryExpression(SyntaxKind.SuppressNullableWarningExpression, HookName.IdentifierName()), "Invoke"),
            Number((int)operation), SF.CastExpression(InvocationSpanType(), allocation)));
    }

    private PropertyDeclarationSyntax WrapperAddress()
        => SF.PropertyDeclaration("nint".IdentifierName(), "Address")
            .AddModifiers(SF.Token(SyntaxKind.PublicKeyword))
            .AddAccessorListAccessors(SF.AccessorDeclaration(SyntaxKind.GetAccessorDeclaration).WithBody(SF.Block(
                CheckAlive(),
                SF.IfStatement(SF.PrefixUnaryExpression(SyntaxKind.LogicalNotExpression,
                        SF.InvocationExpression(Member(SF.PostfixUnaryExpression(SyntaxKind.SuppressNullableWarningExpression,
                                HookName.IdentifierName()), "TryInvoke"))
                            .WithArgumentList(SF.ArgumentList(SF.SeparatedList([
                                SF.Argument(Number((int)MethodMap.Address)),
                                SF.Argument(SF.DeclarationExpression("nint".IdentifierName(),
                                        SF.SingleVariableDesignation(ResultParameter.Identifier())))
                                    .WithRefOrOutKeyword(SF.Token(SyntaxKind.OutKeyword)),
                            ])))),
                    SF.ThrowStatement(New("global::System.MissingMethodException".IdentifierName(),
                        "The shared hook adapter does not support Address.".Literal()))),
                SF.ReturnStatement(ResultParameter.IdentifierName()))));

    private MethodDeclarationSyntax WrapperInvoke(bool original)
    {
        var statements = new List<StatementSyntax>
        {
            CheckAlive(),
            SF.IfStatement(SF.PrefixUnaryExpression(SyntaxKind.LogicalNotExpression, CanInvokeName.IdentifierName()),
                SF.ThrowStatement(New("global::System.InvalidOperationException".IdentifierName(),
                    "Invoking a shared hook requires matching return and argument sizes.".Literal()))),
        };
        if (!IsVoid)
            statements.Add(ResultParameter.Local(ReturnType, SF.DefaultExpression(ReturnType)));
        statements.Add(DispatchInvocation(original ? MethodMap.InvokeOriginal : MethodMap.Invoke,
            new[] { IsVoid ? Number(0) : Address(ResultParameter) }
                .Concat(_signature.Parameters.Select((_, i) => Address($"a{i}")))));
        if (!IsVoid)
            statements.Add(SF.ReturnStatement(ResultParameter.IdentifierName()));
        return Method(ReturnType,     original ? "InvokeOriginal" : "Invoke", NativeParameters(false), statements,
            SyntaxKind.PublicKeyword, SyntaxKind.UnsafeKeyword);
    }

    private ConstructorDeclarationSyntax WrapperConstructor()
    {
        var factory = SF.ParenthesizedLambdaExpression()
            .WithExpressionBody(New(AdapterType.IdentifierName(), Ids("log", "interop", "version", "hookData")));
        var getData = SF.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, "plugin".IdentifierName(),
            SF.GenericName("GetOrCreateData")
                .AddTypeArgumentListArguments("global::Dalamud.Plugin.Ipc.IIdDataShareAdapter".IdentifierName()));
        return SF.ConstructorDeclaration(name.Identifier()).AddModifiers(SF.Token(SyntaxKind.PublicKeyword))
            .WithParameterList(SF.ParameterList(SF.SeparatedList(WrapperParameters())))
            .WithInitializer(SF.ConstructorInitializer(SyntaxKind.BaseConstructorInitializer,
                Arguments("plugin".IdentifierName(),
                    SF.InterpolatedStringExpression(SF.Token(SyntaxKind.InterpolatedStringStartToken))
                        .AddContents(
                            SF.Interpolation("tag".IdentifierName()),
                            SF.InterpolatedStringText(SF.Token(default, SyntaxKind.InterpolatedStringTextToken, ".", ".", default)),
                            SF.Interpolation("version".IdentifierName())))))
            .WithBody(SF.Block(
                Assign(HookName.IdentifierName(), Call(getData, "Tag".IdentifierName(), factory)),
                SF.TryStatement(SF.Block(
                        Assign(CanInvokeName.IdentifierName(), Call(VerificationName.IdentifierName()))
                    ),
                    SF.SingletonList(SF.CatchClause().WithBlock(SF.Block(
                        Exec(Call("Dispose".IdentifierName())),
                        SF.ThrowStatement())
                    )), null)));
    }

    private static IEnumerable<ParameterSyntax> WrapperParameters()
        =>
        [
            "log".Parameter("global::Luna.LunaLogger"),
            "interop".Parameter("global::Dalamud.Plugin.Services.IGameInteropProvider"),
            "plugin".Parameter("global::Dalamud.Plugin.IDalamudPluginInterface"),
            "version".Parameter("global::System.Version"),
            "tag".Parameter("string"),
            "hookData".Parameter("global::Luna.HookResolveData"),
        ];

    #endregion

    #region Verification

    private MethodDeclarationSyntax VerifyCompatibility()
        => Method(Bool, VerificationName, [],
        [
            CompatibilitySizes(),
            SF.IfStatement(SF.PrefixUnaryExpression(SyntaxKind.LogicalNotExpression,
                    SF.InvocationExpression(Member(SF.PostfixUnaryExpression(SyntaxKind.SuppressNullableWarningExpression,
                            HookName.IdentifierName()), "TryInvoke"))
                        .WithArgumentList(SF.ArgumentList(SF.SeparatedList([
                            SF.Argument(Number((int)MethodMap.CheckCompatibility)),
                            SF.Argument("sizes".IdentifierName()),
                            SF.Argument(SF.DeclarationExpression(Bool,
                                    SF.SingleVariableDesignation("canInvoke".Identifier())))
                                .WithRefOrOutKeyword(SF.Token(SyntaxKind.OutKeyword)),
                        ])))),
                SF.ThrowStatement(New("global::System.MissingMethodException".IdentifierName(),
                    "The shared hook adapter does not support CheckCompatibility.".Literal()))),
            SF.ReturnStatement("canInvoke".IdentifierName()),
        ], SyntaxKind.ProtectedKeyword, SyntaxKind.OverrideKeyword, SyntaxKind.UnsafeKeyword);

    private MethodDeclarationSyntax CheckCompatibility()
    {
        var sizes    = "sizes".IdentifierName();
        var expected = CompatibilitySizeExpressions().ToArray();
        var statements = new List<StatementSyntax>
        {
            "canInvoke".Local(Bool, SF.LiteralExpression(SyntaxKind.TrueLiteralExpression)),
            SF.IfStatement(
                SF.BinaryExpression(SyntaxKind.NotEqualsExpression, Member(sizes, "Length"), Number(expected.Length)),
                CompatibilityFailure($"Shared hook signature must contain a return size and {_signature.Parameters.Length} argument sizes.")),
        };
        for (var i = 0; i < expected.Length; ++i)
        {
            var actual = SF.ElementAccessExpression(sizes)
                .WithArgumentList(SF.BracketedArgumentList(
                    SF.SingletonSeparatedList(SF.Argument(Number(i)))));
            var incompatible = i is 0 && IsVoid
                ? SF.BinaryExpression(SyntaxKind.NotEqualsExpression, actual, Number(0))
                : SF.BinaryExpression(SyntaxKind.LogicalOrExpression,
                    SF.BinaryExpression(SyntaxKind.LessThanOrEqualExpression, actual, Number(0)),
                    SF.BinaryExpression(SyntaxKind.GreaterThanExpression,     actual, expected[i]));
            statements.Add(SF.IfStatement(
                incompatible,
                CompatibilityFailure(i is 0
                    ? IsVoid
                        ? "Shared hook consumer must have a void return."
                        : "Shared hook consumer return size must be positive and no larger than the owner's return size."
                    : $"Shared hook consumer argument {i - 1} size must be positive and no larger than the owner's argument size.")));
            statements.Add(Assign("canInvoke".IdentifierName(),
                SF.BinaryExpression(SyntaxKind.LogicalAndExpression, "canInvoke".IdentifierName(),
                    SF.BinaryExpression(SyntaxKind.EqualsExpression, actual, expected[i]))));
        }

        statements.Add(SF.ReturnStatement("canInvoke".IdentifierName()));
        return Method(Bool,            "CheckCompatibility", ["sizes".Parameter(CompatibilitySpanType())], statements,
            SyntaxKind.PrivateKeyword, SyntaxKind.UnsafeKeyword);
    }

    private static TypeSyntax CompatibilitySpanType()
        => SF.GenericName("global::System.ReadOnlySpan".Identifier()).AddTypeArgumentListArguments(Int);

    private IEnumerable<ExpressionSyntax> CompatibilitySizeExpressions()
    {
        yield return IsVoid ? Number(0) : SF.SizeOfExpression(ReturnType);

        foreach (var parameter in _signature.Parameters)
            yield return SF.SizeOfExpression(parameter.Type.GetTypeSyntax());
    }

    private LocalDeclarationStatementSyntax CompatibilitySizes()
    {
        var arrayType = SF.ArrayType(Int).AddRankSpecifiers(SF.ArrayRankSpecifier(
            SF.SingletonSeparatedList<ExpressionSyntax>(SF.OmittedArraySizeExpression())));
        var allocation = SF.StackAllocArrayCreationExpression(arrayType)
            .WithInitializer(SF.InitializerExpression(SyntaxKind.ArrayInitializerExpression,
                SF.SeparatedList(CompatibilitySizeExpressions())));
        return "sizes".Local(CompatibilitySpanType(), allocation);
    }

    private static ThrowStatementSyntax CompatibilityFailure(string message)
        => SF.ThrowStatement(New("global::System.ArgumentException".IdentifierName(), message.Literal()));

    #endregion
}
