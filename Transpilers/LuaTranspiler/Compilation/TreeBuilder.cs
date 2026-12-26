using Cryptex;
using Cryptex.Compiler;
using Cryptex.Compiler.Tree;
using Cryptex.VM.Execution;
using Loretta.CodeAnalysis;
using Loretta.CodeAnalysis.Lua;
using Loretta.CodeAnalysis.Lua.Syntax;

namespace LuaTranspiler.Compilation;

/// <summary>Turns the syntax tree of Lua into the shared form, and refuses what is outside the supported subset.</summary>
internal sealed partial class TreeBuilder
{
    private readonly record struct CallFromOutside(FunctionSymbol Function, int Position, CodeLocation Location);

    private readonly HookTable m_hooks = new();
    private readonly List<Function> m_functions = [];
    private readonly Dictionary<string, FunctionSymbol> m_globalFunctions = [];
    private readonly HashSet<string> m_assignedNames = [];
    private readonly Dictionary<string, VariableSymbol> m_globals = [];
    private readonly List<Statement> m_emptyGlobals = [];
    private readonly List<CallFromOutside> m_calls = [];
    private readonly Stack<Dictionary<string, Symbol>> m_scopes = new();

    // The function that is being read, or null outside of all functions.
    private FunctionSymbol? m_function;
    private bool m_hasResult;
    private int m_loops;
    private int m_position;

    // Whether the statement is outside of all blocks, so that it runs once and before the ones after it.
    private bool IsOutside => m_function is null && m_scopes.Count == 1;

    /// <exception cref="ScriptCompileException">The source uses something outside the supported subset.</exception>
    internal static Program Build(CompilationUnitSyntax root, string name)
    {
        var builder = new TreeBuilder();
        foreach (var comment in root.DescendantTrivia().Where(trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)))
            builder.m_hooks.Read(comment.ToString().AsSpan(2), SourceReader.LocationOf(comment.GetLocation()));

        var main = new Function("main");
        builder.FindNames(root);
        builder.m_scopes.Push([]);
        var body = builder.ReadStatements(root.Statements);
        main.Body = [.. builder.m_emptyGlobals, .. body];
        builder.CheckCalls();
        return new Program(name, [main, .. builder.m_functions]) { Hooks = builder.m_hooks.Signatures, MixesNumbers = true };
    }

    // Functions can call global functions that are declared after them.
    private void FindNames(CompilationUnitSyntax root)
    {
        var position = 0;
        foreach (var statement in root.Statements.Statements)
        {
            if (statement is FunctionDeclarationStatementSyntax { Name: SimpleFunctionNameSyntax { Name: var name } } declaration
                && !m_globalFunctions.TryAdd(name.Text, NewFunction(name.Text, declaration, declaration.Parameters, position)))
                throw Error(declaration, $"The function '{name.Text}' is declared twice.");
            position++;
        }

        foreach (var assignment in root.DescendantNodes().OfType<AssignmentStatementSyntax>())
        foreach (var target in assignment.Variables.OfType<IdentifierNameSyntax>())
            m_assignedNames.Add(target.Name);
    }

    private static FunctionSymbol NewFunction(string name, SyntaxNode node, ParameterListSyntax parameters, int position)
    {
        List<Variable> variables = [];
        foreach (var parameter in parameters.Parameters)
            variables.Add(parameter is NamedParameterSyntax named
                ? new Variable(named.Name)
                : throw Error(parameter, "A function with '...' is not supported."));
        return new FunctionSymbol(name, new Function(name, At(node)) { Parameters = variables }, position);
    }

    // A function exists from its declaration on. So everything that a call can reach must have been declared before it.
    private void CheckCalls()
    {
        foreach (var call in m_calls)
        {
            HashSet<FunctionSymbol> seen = new(ReferenceEqualityComparer.Instance) { call.Function };
            var waiting = new Queue<FunctionSymbol>(seen);
            while (waiting.TryDequeue(out var function))
            {
                if (function.Position > call.Position)
                    throw new ScriptCompileException(function == call.Function
                        ? $"The function '{function.Name}' is declared further down, so it does not exist yet."
                        : $"'{call.Function.Name}' needs the function '{function.Name}', which is declared further down and does not exist yet.", call.Location);
                foreach (var next in function.Calls.Where(seen.Add))
                    waiting.Enqueue(next);
            }
        }
    }

    private List<Statement> ReadBlock(StatementListSyntax statements)
    {
        m_scopes.Push([]);
        var result = ReadStatements(statements);
        m_scopes.Pop();
        return result;
    }

    private List<Statement> ReadStatements(StatementListSyntax list)
    {
        List<Statement> result = [];
        var hasReturned = false;
        foreach (var statement in list.Statements)
        {
            if (IsOutside)
                m_position++;
            if (statement is EmptyStatementSyntax)
                continue;
            if (hasReturned)
                throw Error(statement, "'return' has to be the last statement of a block.");
            hasReturned = statement is ReturnStatementSyntax;
            Read(statement, result);
        }

        return result;
    }

    private void Read(StatementSyntax statement, List<Statement> result)
    {
        if (!System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw Error(statement, "The code is nested too deeply.");

        var at = At(statement);
        switch (statement)
        {
            case LocalVariableDeclarationStatementSyntax declaration:
                ReadLocal(declaration, result);
                break;
            case AssignmentStatementSyntax assignment:
                ReadAssignment(assignment, result);
                break;
            case ExpressionStatementSyntax call:
                result.Add(ReadCallStatement(call.Expression));
                break;
            case DoStatementSyntax block:
                result.AddRange(ReadBlock(block.Body));
                break;
            case IfStatementSyntax branch:
                result.Add(ReadIf(branch));
                break;
            case WhileStatementSyntax loop:
            {
                var condition = Condition(loop.Condition);
                result.Add(new Loop(at, condition, new Block(at, ReadLoopBody(loop.Body))));
                break;
            }
            case RepeatUntilStatementSyntax loop:
                result.Add(ReadRepeat(loop));
                break;
            case NumericForStatementSyntax loop:
                ReadFor(loop, result);
                break;
            case GenericForStatementSyntax loop:
                ReadFor(loop, result);
                break;
            case BreakStatementSyntax:
                result.Add(m_loops > 0 ? new Break(at) : throw Error(statement, "There is no loop here."));
                break;
            case ReturnStatementSyntax returned:
                result.Add(ReadReturn(returned));
                break;
            case FunctionDeclarationStatementSyntax { Name: SimpleFunctionNameSyntax { Name: var name } } declaration:
                CheckPlace(statement);
                if (Find(name.Text) is not FunctionSymbol function || function != m_globalFunctions[name.Text])
                    throw Error(statement, $"The name '{name.Text}' is already used for something else.");
                ReadFunction(function, declaration.Body);
                break;
            case FunctionDeclarationStatementSyntax:
                throw Error(statement, "Only functions with a simple name are supported, not functions in tables.");
            case LocalFunctionDeclarationStatementSyntax declaration:
            {
                CheckPlace(statement);
                var local = NewFunction(declaration.Name.Name, declaration, declaration.Parameters, m_position - 1);
                m_scopes.Peek()[declaration.Name.Name] = local;
                ReadFunction(local, declaration.Body);
                break;
            }
            case GotoStatementSyntax or GotoLabelStatementSyntax:
                throw Error(statement, "'goto' and labels are not supported.");
            case ContinueStatementSyntax:
                throw Error(statement, "Lua has no 'continue'.");
            default:
                throw Error(statement, $"{Describe(statement)} is not supported.");
        }
    }

    private void CheckPlace(SyntaxNode function)
    {
        if (!IsOutside)
            throw Error(function, "A function can only be declared outside of all blocks and other functions.");
    }

    private void ReadFunction(FunctionSymbol function, StatementListSyntax body)
    {
        m_function = function;
        m_hasResult = body.DescendantNodes().OfType<ReturnStatementSyntax>().Any(r => r.Expressions.Count > 0);

        Dictionary<string, Symbol> scope = [];
        foreach (var parameter in function.Function.Parameters)
            scope[parameter.Name!] = new VariableSymbol(parameter, function, false);
        m_scopes.Push(scope);
        var statements = ReadStatements(body);
        m_scopes.Pop();
        // Without a "return" at the end, the caller gets nil.
        if (m_hasResult && Reachability.ReachesEnd(statements))
            statements.Add(new Return(function.Function.Location, new Nil(function.Function.Location)));

        function.Function.Body = statements;
        m_functions.Add(function.Function);
        m_function = null;
        m_hasResult = false;
    }

    private Return ReadReturn(ReturnStatementSyntax statement)
    {
        var at = At(statement);
        if (statement.Expressions.Count > 1)
            throw Error(statement.Expressions[1], "Only one result is supported.");
        if (statement.Expressions.Count == 0)
            return new Return(at, m_hasResult ? new Nil(at) : null);
        if (m_function is null)
            throw Error(statement, "A script cannot return a value; use os.exit(n) for an exit code.");
        return new Return(at, Value(statement.Expressions[0]));
    }

    private void ReadLocal(LocalVariableDeclarationStatementSyntax declaration, List<Statement> result)
    {
        var values = declaration.EqualsValues?.Values;
        if (declaration.Names is [{ Attribute: null } single] && values is [AnonymousFunctionExpressionSyntax lambda])
        {
            CheckPlace(declaration);
            var function = NewFunction(single.Name, declaration, lambda.Parameters, m_position - 1);
            ReadFunction(function, lambda.Body);
            m_scopes.Peek()[single.Name] = function;
            return;
        }

        List<Expression> expressions = [];
        if (values is not null)
            foreach (var value in values)
                expressions.Add(Value(value));

        // The names are only known after the values, so "local x = x" reads an outer x.
        List<(string Name, Symbol Symbol)> symbols = [];
        List<Variable?> targets = [];
        for (var i = 0; i < declaration.Names.Count; i++)
        {
            var name = declaration.Names[i];
            if (name.Attribute is { Name: not "const" } attribute)
                throw Error(attribute, $"<{attribute.Name}> is not supported, only <const>.");

            if (name.Attribute is not null && i < expressions.Count && expressions[i] is Constant constant)
            {
                symbols.Add((name.Name, new ConstantSymbol(constant)));
                targets.Add(null);
                continue;
            }

            var variable = new Variable(name.Name);
            symbols.Add((name.Name, new VariableSymbol(variable, m_function, name.Attribute is not null)));
            targets.Add(variable);
        }

        var at = At(declaration);
        for (var i = 0; i < Math.Max(targets.Count, expressions.Count); i++)
            if (i >= targets.Count)
                result.Add(new Evaluate(at, expressions[i]));
            else if (targets[i] is { } target)
                // Also without a value, because a loop could have left one from the last round.
                result.Add(Assign(at, target, i < expressions.Count ? expressions[i] : new Nil(at)));
        foreach (var (name, symbol) in symbols)
            m_scopes.Peek()[name] = symbol;
    }

    private void ReadAssignment(AssignmentStatementSyntax assignment, List<Statement> result)
    {
        var at = At(assignment);
        var values = assignment.EqualsValues.Values;
        if (assignment.Variables.Count == 1 && values.Count == 1)
        {
            // A new global variable needs no nil at the start of the script if the first use is an assignment that always runs.
            if (IsOutside && assignment.Variables[0] is IdentifierNameSyntax { Name: var name })
            {
                var first = Value(values[0]);
                if (Find(name, false) is null)
                    m_globals.Add(name, new VariableSymbol(new Variable(name), null, false));
                result.Add(new Evaluate(at, ReadTarget(assignment.Variables[0], null)(first)));
                return;
            }

            var write = ReadTarget(assignment.Variables[0], null);
            result.Add(new Evaluate(at, write(Value(values[0]))));
            return;
        }

        // Everything is evaluated before the first assignment, so that "a, b = b, a" works.
        var writes = assignment.Variables.Select(target => ReadTarget(target, result)).ToArray();
        var results = values.Select(value => Keep(Value(value), result)).ToArray();
        for (var i = 0; i < writes.Length; i++)
            result.Add(new Evaluate(at, writes[i](i < results.Length ? results[i]() : new Nil(at))));
    }

    /// <summary>Reads the left side of an assignment.</summary>
    /// <param name="before">Gets the statements that evaluate the table and the index, if they have to come first.</param>
    /// <returns>Makes the assignment from its value.</returns>
    private Func<Expression, Expression> ReadTarget(SyntaxNode target, List<Statement>? before)
    {
        var at = At(target);
        switch (target)
        {
            case IdentifierNameSyntax identifier:
            {
                var symbol = Find(identifier.Name) switch
                {
                    VariableSymbol { IsConstant: false } variable => variable,
                    VariableSymbol or ConstantSymbol => throw Error(target, $"'{identifier.Name}' is constant and cannot be changed."),
                    FunctionSymbol => throw Error(target, $"'{identifier.Name}' is a function, which cannot be replaced."),
                    _ => throw Error(target, $"A function cannot set the global variable '{identifier.Name}'; declare it with 'local'.")
                };
                if (symbol.Owner != m_function)
                    throw Error(target, Outside(identifier.Name));
                return value => new Assignment(at, symbol.Variable, value);
            }
            case ElementAccessExpressionSyntax access:
            {
                var list = Value(access.Expression);
                var index = Index(access.KeyExpression);
                if (before is null)
                    return value => new SetElement(at, list, index, value) { IsTable = true };

                var keptList = Keep(list, before);
                var keptIndex = Keep(index, before);
                return value => new SetElement(at, keptList(), keptIndex(), value) { IsTable = true };
            }
            case MemberAccessExpressionSyntax:
                throw Error(target, "Tables with names as keys are not supported, only lists.");
            default:
                throw Error(target, "This cannot be assigned to.");
        }
    }

    /// <summary>Evaluates something now, for an expression that is used later.</summary>
    private static Func<Expression> Keep(Expression value, List<Statement> before)
    {
        // Constants need no slot, and an integer one can still become a float.
        if (value is Constant or Nil)
            return () => value with { };

        var variable = new Variable(null);
        before.Add(Assign(value.Location, variable, value));
        return () => new VariableValue(value.Location, variable);
    }

    private static Evaluate Assign(CodeLocation at, Variable variable, Expression value) => new(at, new Assignment(at, variable, value));

    private If ReadIf(IfStatementSyntax branch)
    {
        var at = At(branch);
        var condition = Condition(branch.Condition);
        var then = new Block(at, ReadBlock(branch.Body));

        List<(CodeLocation At, Expression Condition, Statement Then)> others = [];
        foreach (var other in branch.ElseIfClauses)
        {
            var otherCondition = Condition(other.Condition);
            others.Add((At(other), otherCondition, new Block(At(other), ReadBlock(other.Body))));
        }

        Statement? last = branch.ElseClause is { } otherwise ? new Block(At(otherwise), ReadBlock(otherwise.ElseBody)) : null;
        for (var i = others.Count - 1; i >= 0; i--)
            last = new If(others[i].At, others[i].Condition, others[i].Then, last);
        return new If(at, condition, then, last);
    }

    private List<Statement> ReadLoopBody(StatementListSyntax body)
    {
        m_loops++;
        var result = ReadBlock(body);
        m_loops--;
        return result;
    }

    private Loop ReadRepeat(RepeatUntilStatementSyntax loop)
    {
        // The condition can use the local variables of the body.
        m_scopes.Push([]);
        m_loops++;
        var body = ReadStatements(loop.Body);
        m_loops--;
        var condition = Condition(loop.Condition);
        m_scopes.Pop();
        return new Loop(At(loop), new Not(condition.Location, condition), new Block(At(loop), body), ChecksFirst: false);
    }

    private void ReadFor(NumericForStatementSyntax loop, List<Statement> result)
    {
        var at = At(loop);
        var first = Value(loop.InitialValue);
        var last = Value(loop.FinalValue);
        var step = loop.StepValue is null ? new Constant(at, VMValue.FromInteger(1), ValueKind.Integer) : Value(loop.StepValue);
        if (step is Constant { Value.IsFloat: true } && first is Constant { Value: { IsInteger: true } whole })
            first = new Constant(first.Location, VMValue.FromFloat((decimal)whole.AsInteger()), ValueKind.Float);

        // The variable of the source is a copy, because the body may change it.
        var counter = new Variable(null);
        result.Add(Assign(at, counter, first));
        var keptLast = Keep(last, result);
        var keptStep = Keep(step, result);
        VariableValue Counter() => new(at, counter);
        Constant Zero() => new(at, VMValue.FromInteger(0), ValueKind.Integer);
        Comparison UpTo() => new(at, ComparisonOperator.LessOrEqual, "<=", Counter(), keptLast());
        Comparison DownTo() => new(at, ComparisonOperator.GreaterOrEqual, ">=", Counter(), keptLast());

        Expression condition;
        if (step is Constant { Value: var known })
        {
            var sign = known.IsInteger ? known.AsInteger().Sign : Math.Sign(known.AsFloat());
            condition = sign switch
            {
                > 0 => UpTo(),
                < 0 => DownTo(),
                _ => throw Error(loop.StepValue!, "The step of a loop cannot be 0.")
            };
        }
        else
        {
            result.Add(new If(at, new Comparison(at, ComparisonOperator.Equal, "==", keptStep(), Zero()), new Fail(at, ErrorCodes.VM2043_LoopStepIsZero), null));
            condition = new Logical(at, false,
                new Logical(at, true, new Comparison(at, ComparisonOperator.Greater, ">", keptStep(), Zero()), UpTo()),
                new Logical(at, true, new Comparison(at, ComparisonOperator.Less, "<", keptStep(), Zero()), DownTo()));
        }

        var name = loop.Identifier.Name;
        var variable = new Variable(name);
        m_scopes.Push(new Dictionary<string, Symbol> { [name] = new VariableSymbol(variable, m_function, false) });
        var body = ReadLoopBody(loop.Body);
        m_scopes.Pop();
        result.Add(new Loop(at, condition, new Block(at, [Assign(at, variable, Counter()), .. body]),
            Assign(at, counter, new Binary(at, BinaryOperator.Add, "+", Counter(), keptStep()))));
    }

    private void ReadFor(GenericForStatementSyntax loop, List<Statement> result)
    {
        var at = At(loop);
        if (loop.Expressions is not [FunctionCallExpressionSyntax { Expression: IdentifierNameSyntax { Name: "ipairs" } } call] || Find("ipairs") is not null)
            throw Error(loop.Expressions[0], "'for ... in' only supports ipairs(list).");
        if (loop.Identifiers.Count > 2)
            throw Error(loop.Identifiers[2], "ipairs gives an index and a value, so there can be two variables.");
        if (Arguments(call.Argument) is not [var argument])
            throw Error(call, "ipairs takes one argument, a list.");

        var list = Keep(Value(argument), result);
        var index = new Variable(null);
        result.Add(Assign(at, index, new Constant(at, VMValue.FromInteger(0), ValueKind.Integer)));

        var position = new Variable(loop.Identifiers[0].Name);
        var item = new Variable(loop.Identifiers.Count > 1 ? loop.Identifiers[1].Name : null);
        Dictionary<string, Symbol> scope = new() { [position.Name!] = new VariableSymbol(position, m_function, false) };
        if (item.Name is not null)
            scope[item.Name] = new VariableSymbol(item, m_function, false);
        m_scopes.Push(scope);
        var body = ReadLoopBody(loop.Body);
        m_scopes.Pop();

        var one = new Constant(at, VMValue.FromInteger(1), ValueKind.Integer);
        result.Add(new Loop(at, null, new Block(at,
            [
                Assign(at, item, new Element(at, list(), new VariableValue(at, index)) { IsTable = true }),
                new If(at, new IsNil(at, new VariableValue(at, item)), new Break(at), null),
                Assign(at, position, new Binary(at, BinaryOperator.Add, "+", new VariableValue(at, index), one)),
                .. body
            ]),
            new Evaluate(at, new Step(at, index, true, true, "++"))));
    }

    /// <param name="name">The name.</param>
    /// <param name="canAdd">Whether a global variable that is assigned somewhere is added when its name is first used.</param>
    private Symbol? Find(string name, bool canAdd = true)
    {
        foreach (var scope in m_scopes)
            if (scope.TryGetValue(name, out var symbol))
                return symbol;
        if (m_globalFunctions.TryGetValue(name, out var function))
            return function;
        if (m_function is not null)
            return null;
        if (m_globals.TryGetValue(name, out var known))
            return known;
        if (!canAdd || !m_assignedNames.Contains(name))
            return null;

        var global = new VariableSymbol(new Variable(name), null, false);
        m_globals.Add(name, global);
        // It is nil until something is assigned.
        var at = new CodeLocation(1, 1);
        m_emptyGlobals.Add(Assign(at, global.Variable, new Nil(at)));
        return global;
    }

    private static string Outside(string name)
        => $"'{name}' is declared outside of the function. Only a <const> with a fixed value can be used there; pass others as an argument.";

    private static CodeLocation At(SyntaxNode node) => SourceReader.LocationOf(node.GetLocation());

    private static ScriptCompileException Error(SyntaxNode node, string message) => new(message, At(node));

    private static string Describe(SyntaxNode node) => node.Kind().ToString();
}
