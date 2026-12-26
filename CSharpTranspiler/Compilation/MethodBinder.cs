using Cryptex;
using Cryptex.Compiler;
using Cryptex.Compiler.Tree;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSharpTranspiler.Compilation;

/// <summary>Turns one method into the shared form. This part has the statements.</summary>
internal sealed partial class MethodBinder
{
    private readonly IReadOnlyDictionary<string, Method> m_methods;
    private readonly HookDeclarations m_hooks;
    private readonly TypeReader m_types;
    private readonly Scopes m_scopes;

    /// <summary>The type that <c>return</c> needs. For the start of the script it is the exit code.</summary>
    private readonly CSharpType m_result;

    private readonly bool m_isStart;
    private readonly bool m_isStatic;
    private int m_loopDepth;

    private MethodBinder(IReadOnlyDictionary<string, Local>? constants, IReadOnlyDictionary<string, Method> methods, HookDeclarations hooks, TypeReader types,
        CSharpType result, bool isStart, bool isStatic = false)
    {
        m_methods = methods;
        m_hooks = hooks;
        m_types = types;
        m_scopes = new Scopes(constants);
        m_result = result;
        m_isStart = isStart;
        m_isStatic = isStatic;
    }

    /// <summary>Reads statements outside of a class, and the functions between them.</summary>
    internal static Function BindStart(string name, List<StatementSyntax> statements, IReadOnlyDictionary<string, Method> methods,
        HookDeclarations hooks, TypeReader types)
    {
        var firstResult = statements.Where(statement => statement is not LocalFunctionStatementSyntax)
            .SelectMany(statement => statement.DescendantNodesAndSelf().OfType<ReturnStatementSyntax>())
            .FirstOrDefault(statement => statement.Expression is not null);
        var binder = new MethodBinder(null, methods, hooks, types, firstResult is null ? CSharpType.Void : CSharpType.Int, true);
        var function = new Function(name) { Body = binder.BindScope(statements) };
        if (firstResult is not null && Reachability.ReachesEnd(function.Body))
            throw Errors.At(firstResult, "The script returns an exit code here, but not on every path.");
        return function;
    }

    /// <summary>Reads the method <c>Main</c>.</summary>
    internal static Function BindStart(MethodDeclarationSyntax main, bool hasExitCode, IReadOnlyDictionary<string, Local> constants,
        IReadOnlyDictionary<string, Method> methods, HookDeclarations hooks, TypeReader types)
    {
        var binder = new MethodBinder(constants, methods, hooks, types, hasExitCode ? CSharpType.Int : CSharpType.Void, true);
        var body = binder.BindBody(main.Body, main.ExpressionBody?.Expression, Errors.LocationOf(main));
        return hasExitCode && Reachability.ReachesEnd(body)
            ? throw Errors.At(main, "'Main' does not return a value on every path.")
            : new Function(main.Identifier.ValueText, Errors.LocationOf(main)) { Body = body };
    }

    internal static Function Bind(Method method, IReadOnlyDictionary<string, Local> constants, IReadOnlyDictionary<string, Method> methods,
        HookDeclarations hooks, TypeReader types)
    {
        var binder = new MethodBinder(constants, methods, hooks, types, method.Result, false, method.IsStatic);
        binder.m_scopes.Enter(method.Parameters.Parameters.Select(parameter => parameter.Identifier));
        for (var i = 0; i < method.ParameterTypes.Count; i++)
        {
            var local = binder.m_scopes.Find(method.Parameters.Parameters[i].Identifier.ValueText)!;
            local.Variable = method.Function.Parameters[i];
            local.Type = method.ParameterTypes[i];
        }

        method.Function.Body = binder.BindBody(method.Body, method.Expression, method.Function.Location);
        return method.Function;
    }

    /// <summary>Reads the constants of a class.</summary>
    internal static IEnumerable<(Local Local, CodeLocation Location)> BindConstants(VariableDeclarationSyntax declaration,
        IReadOnlyDictionary<string, Local> known, TypeReader types)
    {
        var binder = new MethodBinder(known, new Dictionary<string, Method>(), new HookDeclarations(), types, CSharpType.Void, false);
        foreach (var declarator in declaration.Variables)
        {
            var local = new Local(declarator.Identifier.ValueText);
            binder.DeclareConstant(local, declaration, declarator);
            yield return (local, Errors.LocationOf(declarator));
        }
    }

    private IReadOnlyList<Statement> BindBody(BlockSyntax? body, ExpressionSyntax? expression, CodeLocation location)
    {
        if (expression is null)
            return BindScope(body!.Statements);

        return m_result == CSharpType.Void
            ? [BindEffectStatement(expression)]
            : [Return(location, BindTo(expression, m_result))];
    }

    private List<Statement> BindScope(IReadOnlyList<StatementSyntax> statements)
    {
        m_scopes.Enter(statements.SelectMany(NamesOf));
        var result = statements.Select(Bind).ToList();
        m_scopes.Leave();
        return result;
    }

    private static IEnumerable<SyntaxToken> NamesOf(StatementSyntax statement) => statement switch
    {
        LocalDeclarationStatementSyntax declaration => declaration.Declaration.Variables.Select(declarator => declarator.Identifier),
        LocalFunctionStatementSyntax function => [function.Identifier],
        _ => []
    };

    private Statement Bind(StatementSyntax statement)
    {
        Errors.EnsureStack(statement);
        if (statement.AttributeLists.FirstOrDefault() is { } attribute)
            throw Errors.NotSupported(attribute);

        var location = Errors.LocationOf(statement);
        switch (statement)
        {
            case BlockSyntax block:
                return new Block(location, BindScope(block.Statements));
            case EmptyStatementSyntax:
                return new Block(location, []);
            case LocalDeclarationStatementSyntax declaration:
                return BindDeclaration(declaration);
            case LocalFunctionStatementSyntax function when m_isStart && m_scopes.IsOutermost && m_methods.TryGetValue(function.Identifier.ValueText, out var method)
                                                           && method.Parameters == function.ParameterList:
                Bind(method, m_scopes.Outermost, m_methods, m_hooks, m_types);
                return new Block(location, []);
            case LocalFunctionStatementSyntax:
                throw Errors.At(statement, "A function can only be declared outside of all blocks and other functions.");
            case ExpressionStatementSyntax effect:
                return BindEffectStatement(effect.Expression);
            case IfStatementSyntax branch:
                return BindIf(branch);
            case WhileStatementSyntax loop:
                return new Loop(location, BindCondition(loop.Condition).Node, BindLoopBody(loop.Statement));
            case DoStatementSyntax loop:
            {
                var body = BindLoopBody(loop.Statement);
                return new Loop(location, BindCondition(loop.Condition).Node, body, ChecksFirst: false);
            }
            case ForStatementSyntax loop:
                return BindFor(loop);
            case ForEachStatementSyntax loop:
                return BindForEach(loop);
            case BreakStatementSyntax when m_loopDepth > 0:
                return new Break(location);
            case ContinueStatementSyntax when m_loopDepth > 0:
                return new Continue(location);
            case BreakStatementSyntax or ContinueStatementSyntax:
                throw Errors.At(statement, "There is no loop here.");
            case ReturnStatementSyntax result:
                return BindReturn(result);
            default:
                throw Errors.NotSupported(statement);
        }
    }

    private Statement BindEffectStatement(ExpressionSyntax effect) => effect is InvocationExpressionSyntax call && IsWriteLine(call)
        ? BindWriteLine(Errors.LocationOf(effect), call)
        : new Evaluate(Errors.LocationOf(effect), BindEffect(effect));

    private Block BindDeclaration(LocalDeclarationStatementSyntax statement)
    {
        if (!statement.UsingKeyword.IsKind(SyntaxKind.None) || !statement.AwaitKeyword.IsKind(SyntaxKind.None))
            throw Errors.At(statement, "'using' is not supported.");
        if (statement.Modifiers.FirstOrDefault(modifier => !modifier.IsKind(SyntaxKind.ConstKeyword)) is { RawKind: not 0 } modifier)
            throw Errors.At(statement, $"'{modifier.ValueText}' is not supported here.");

        if (!statement.IsConst)
            return new Block(Errors.LocationOf(statement), BindVariables(statement.Declaration));

        foreach (var declarator in statement.Declaration.Variables)
            DeclareConstant(m_scopes.Find(declarator.Identifier.ValueText)!, statement.Declaration, declarator);
        return new Block(Errors.LocationOf(statement), []);
    }

    private void DeclareConstant(Local local, VariableDeclarationSyntax declaration, VariableDeclaratorSyntax declarator)
    {
        if (IsVar(declaration.Type))
            throw Errors.At(declaration.Type, "A constant needs a type.");

        var type = m_types.Read(declaration.Type);
        if (declarator.ArgumentList is not null || declarator.Initializer is not { } initializer)
            throw Errors.At(declarator, $"'{local.Name}' needs a value.");
        var value = BindTo(initializer.Value, type);
        if (!value.IsConstant)
            throw Errors.At(initializer.Value, $"The value of '{local.Name}' is not constant.");

        local.Type = type;
        local.Constant = value;
        local.Protection = "is constant";
    }

    private List<Statement> BindVariables(VariableDeclarationSyntax declaration)
    {
        var isVar = IsVar(declaration.Type);
        if (isVar && declaration.Variables.Count > 1)
            throw Errors.At(declaration, "'var' can only declare one variable.");

        var type = isVar ? null : m_types.Read(declaration.Type);
        var result = new List<Statement>();
        foreach (var declarator in declaration.Variables)
        {
            if (declarator.ArgumentList is not null || declarator.Initializer is not { } initializer)
                throw Errors.At(declarator, $"'{declarator.Identifier.ValueText}' needs a value.");

            var value = type is null ? BindValue(initializer.Value) : BindTo(initializer.Value, type);
            if (value.Type == CSharpType.UInt || value.Type == CSharpType.ULong)
                throw Errors.At(initializer.Value, $"The type '{value.Type}' is not supported.");
            var variable = Declare(declarator.Identifier.ValueText, value.Type);
            result.Add(new Evaluate(Errors.LocationOf(declarator), new Assignment(value.Location, variable, value.Node)));
        }

        return result;
    }

    private Variable Declare(string name, CSharpType type, string? protection = null)
    {
        var local = m_scopes.Find(name)!;
        local.Type = type;
        local.Protection = protection;
        return local.Variable = new Variable(name, type.Kind);
    }

    private static bool IsVar(TypeSyntax type) => type is IdentifierNameSyntax { Identifier.ValueText: "var" };

    private Statement BindIf(IfStatementSyntax branch)
    {
        var condition = BindCondition(branch.Condition);
        var then = BindEmbedded(branch.Statement);
        var otherwise = branch.Else is null ? null : BindEmbedded(branch.Else.Statement);
        if (condition.Constant is not { } constant)
            return new If(Errors.LocationOf(branch), condition.Node, then, otherwise);

        // C# does not count the other branch when it looks for paths without a "return".
        return Operators.IsTrue(constant) ? then : otherwise ?? new Block(then.Location, []);
    }

    private Value BindCondition(ExpressionSyntax condition)
    {
        var value = BindValue(condition);
        return value.Type == CSharpType.Bool ? value : throw Errors.At(condition, $"A condition must be a 'bool', not '{value.Type}'.");
    }

    private Statement BindEmbedded(StatementSyntax statement)
    {
        if (statement is LocalDeclarationStatementSyntax or LocalFunctionStatementSyntax)
            throw Errors.At(statement, "A declaration needs a block around it here.");
        return Bind(statement);
    }

    private Statement BindLoopBody(StatementSyntax body)
    {
        m_loopDepth++;
        var result = BindEmbedded(body);
        m_loopDepth--;
        return result;
    }

    private Block BindFor(ForStatementSyntax loop)
    {
        var location = Errors.LocationOf(loop);
        m_scopes.Enter(loop.Declaration?.Variables.Select(declarator => declarator.Identifier) ?? []);
        var statements = loop.Declaration is null
            ? loop.Initializers.Select(BindEffectStatement).ToList()
            : BindVariables(loop.Declaration);
        var condition = loop.Condition is null ? null : BindCondition(loop.Condition).Node;
        // Before the body, although it runs later, so that errors are found in the order of the source.
        var update = loop.Incrementors.Select(BindEffectStatement).ToList();
        statements.Add(new Loop(location, condition, BindLoopBody(loop.Statement), new Block(location, update)));
        m_scopes.Leave();
        return new Block(location, statements);
    }

    private Statement BindForEach(ForEachStatementSyntax loop)
    {
        if (!loop.AwaitKeyword.IsKind(SyntaxKind.None))
            throw Errors.At(loop, "'await' is not supported.");

        var location = Errors.LocationOf(loop);
        m_scopes.Enter([loop.Identifier]);
        var source = BindValue(loop.Expression);
        var element = source.Type is ListType list ? list.Element
            : source.Type == CSharpType.String ? CSharpType.Char
            : throw Errors.At(loop.Expression, $"'{source.Type}' has no elements.");

        var sourceVariable = new Variable(null, source.Type.Kind);
        var index = new Variable(null, ValueKind.Integer);
        var item = new Value(new Element(location, Read(sourceVariable), Read(index)), element);
        var type = IsVar(loop.Type) ? element : m_types.Read(loop.Type);
        // The type may need a cast, which C# makes here without one in the source.
        var converted = Conversions.TryCast(item, type) ?? throw Errors.At(loop.Type, $"The elements have the type '{element}', not '{type}'.");
        var variable = Declare(loop.Identifier.ValueText, type, "belongs to 'foreach'");
        var body = BindLoopBody(loop.Statement);
        m_scopes.Leave();

        if (source.Type is ListType { IsArray: true } && type == element)
            return new ForEach(location, variable, source.Node, body);

        // C# throws an exception for the next element if the list was changed.
        var count = new Variable(null, ValueKind.Integer);
        List<Statement> update = [new Evaluate(location, new Step(location, index, true, true, "++"))];
        if (source.Type is ListType { IsArray: false })
            update.Add(new If(location, Compare(ComparisonOperator.NotEqual, new Length(location, Read(sourceVariable)), Read(count)),
                new Fail(location, ErrorCodes.VM2042_ListChangedInLoop), null));

        return new Block(location,
        [
            new Evaluate(location, new Assignment(location, sourceVariable, source.Node)),
            new Evaluate(location, new Assignment(location, count, new Length(location, Read(sourceVariable)))),
            new Evaluate(location, new Assignment(location, index, Value.Of(location, 0, CSharpType.Int).Node)),
            new Loop(location, Compare(ComparisonOperator.Less, Read(index), Read(count)),
                new Block(location, [new Evaluate(location, new Assignment(location, variable, converted.Node)), body]), new Block(location, update))
        ]);

        VariableValue Read(Variable hidden) => new(location, hidden);
        Comparison Compare(ComparisonOperator op, Expression left, Expression right) => new(location, op, "foreach", left, right);
    }

    private Statement BindReturn(ReturnStatementSyntax statement)
    {
        var location = Errors.LocationOf(statement);
        if (statement.Expression is null)
            return m_result == CSharpType.Void ? new Return(location, null) : throw Errors.At(statement, "'return' needs a value here.");
        if (m_result == CSharpType.Void)
            throw Errors.At(statement, "There is no result to return here.");
        return Return(location, BindTo(statement.Expression, m_result));
    }

    private Statement Return(CodeLocation location, Value value)
    {
        if (!m_isStart)
            return new Return(location, value.Node);

        return value.Constant is { } code
            ? new Exit(location, code.AsInteger())
            : throw new ScriptCompileException("An exit code must be constant.", value.Location);
    }

    private static bool IsWriteLine(InvocationExpressionSyntax call) => call.Expression is MemberAccessExpressionSyntax
    {
        RawKind: (int)SyntaxKind.SimpleMemberAccessExpression,
        Expression: IdentifierNameSyntax { Identifier.ValueText: "Console" },
        Name: IdentifierNameSyntax { Identifier.ValueText: "WriteLine" }
    };

    private Print BindWriteLine(CodeLocation location, InvocationExpressionSyntax call)
    {
        if (m_scopes.Find("Console") is not null)
            throw Errors.At(call, "'Console' is a variable here.");
        if (call.ArgumentList.Arguments.Count == 0)
            return new Print(location, Value.Of(location, "").Node);
        if (call.ArgumentList.Arguments.Count > 1)
            throw Errors.At(call, "Console.WriteLine only takes one value; use $\"...\" to print several.");
        return new Print(location, Operators.ToText(BindArgument(call.ArgumentList.Arguments[0])).Node);
    }
}
