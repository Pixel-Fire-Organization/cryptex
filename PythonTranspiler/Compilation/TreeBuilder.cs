using System.Numerics;
using System.Runtime.CompilerServices;
using Cryptex;
using Cryptex.Compiler;
using Cryptex.Compiler.Tree;
using Cryptex.VM.Execution;

namespace PythonTranspiler.Compilation;

/// <summary>Turns the syntax tree of Python into the shared form, and refuses what is outside the supported subset.</summary>
internal sealed partial class TreeBuilder
{
    private readonly record struct CallFromOutside(FunctionSymbol Function, int Position, CodeLocation Location);

    private readonly HookTable m_hooks = new();
    private readonly Dictionary<string, FunctionSymbol> m_functions = [];
    private readonly Dictionary<string, FixedSymbol> m_fixed = [];
    private readonly Dictionary<string, VariableSymbol> m_globals = [];
    private readonly List<CallFromOutside> m_calls = [];

    // Each list comprehension has its own scope.
    private readonly Stack<Dictionary<string, VariableSymbol>> m_scopes = new();

    // The function that is being read, or null outside of all functions.
    private FunctionSymbol? m_function;
    private Dictionary<string, VariableSymbol> m_variables;
    private bool m_hasResult;
    private bool m_hasSys;
    private int m_loops;
    private int m_position;

    private TreeBuilder() => m_variables = m_globals;

    /// <exception cref="ScriptCompileException">The source uses something outside the supported subset.</exception>
    internal static Program Build(SyntaxNode root, IEnumerable<(string Text, CodeLocation Location)> comments, string name)
    {
        var builder = new TreeBuilder();
        foreach (var (text, location) in comments)
            builder.m_hooks.Read(text.AsSpan(1), location);

        var statements = root.Parts.ToArray();
        builder.FindFunctions(statements);
        VariableFinder.Find(statements, builder.m_globals);
        foreach (var function in builder.m_functions.Values)
            if (builder.m_globals.ContainsKey(function.Name))
                throw Error(function.Declaration, $"The name '{function.Name}' is already used for a variable.");
        builder.FindFixedVariables(statements);

        var main = new Function("main");
        List<Statement> body = [];
        foreach (var statement in statements)
        {
            builder.m_position++;
            if (statement.Kind == "function_definition")
                builder.ReadFunction(builder.m_functions[statement.Get("name").Text]);
            else
                builder.Read(statement, body);
        }

        main.Body = body;
        builder.CheckCalls();
        return new Program(name, [main, .. builder.m_functions.Values.Select(function => function.Function)])
        {
            Hooks = builder.m_hooks.Signatures, MixesNumbers = true
        };
    }

    // Functions can call functions that are declared after them.
    private void FindFunctions(IEnumerable<SyntaxNode> statements)
    {
        var position = 0;
        foreach (var statement in statements)
        {
            position++;
            if (statement.Kind != "function_definition")
                continue;

            if (statement.Children[0].Kind == "async")
                throw Error(statement, "'async' is not supported.");
            if (statement.Find("type_parameters") is { } types)
                throw Error(types, "Type parameters are not supported.");
            var name = NameOf(statement.Get("name"));
            var parameters = ReadParameters(statement.Get("parameters"));
            var result = statement.Find("return_type") is { } type ? TypeReader.Read(type) : null;
            var function = new Function(name, statement.Location, result?.Kind)
            {
                Parameters = [.. parameters.Select(parameter => new Variable(parameter.Name, parameter.Hint?.Kind))]
            };
            if (!m_functions.TryAdd(name, new FunctionSymbol(name, function, parameters, result, statement, position)))
                throw Error(statement, $"The function '{name}' is declared twice.");
        }
    }

    private static List<ParameterSymbol> ReadParameters(SyntaxNode list)
    {
        List<ParameterSymbol> result = [];
        foreach (var node in list.Parts)
        {
            var (name, type, value) = node.Kind switch
            {
                "identifier" => (node, null, null),
                "typed_parameter" => (node.Parts.First(), node.Get("type"), null),
                "default_parameter" => (node.Get("name"), null, node.Get("value")),
                "typed_default_parameter" => (node.Get("name"), node.Get("type"), node.Get("value")),
                "positional_separator" or "keyword_separator" => throw Error(node, $"'{node.Text}' between parameters is not supported."),
                _ => throw Unsupported(node)
            };
            if (name.Kind != "identifier")
                throw Unsupported(name);

            var parameter = new ParameterSymbol(NameOf(name), type is null ? null : TypeReader.Read(type), value is null ? null : ReadFixed(value)
                ?? throw Error(value, "The default value of a parameter must be written directly, such as 5 or None."));
            if (result.Any(other => other.Name == parameter.Name))
                throw Error(node, $"There are two parameters '{parameter.Name}'.");
            if (parameter.Default is null && result.Any(other => other.Default is not null))
                throw Error(node, $"'{parameter.Name}' needs a default value, because a parameter in front of it has one.");
            CheckNone(value ?? node, parameter.Default, parameter.Hint, parameter.Name);
            result.Add(parameter);
        }

        return result;
    }

    /// <returns>The value if it is written directly, otherwise <c>null</c>.</returns>
    private static Expression? ReadFixed(SyntaxNode node) => node.Kind switch
    {
        "integer" or "float" or "true" or "false" or "none" => ReadConstant(node),
        "unary_operator" when node.Get("operator").Kind == "-" && node.Get("argument").Kind is "integer" or "float" => Negate(node.Location, ReadConstant(node.Get("argument"))),
        "string" when !node.Children.Any(child => child.Kind == "interpolation") => ReadString(node),
        _ => null
    };

    private void FindFixedVariables(IEnumerable<SyntaxNode> statements)
    {
        var position = 0;
        foreach (var statement in statements)
        {
            position++;
            if (statement.Kind != "expression_statement" || statement.Parts.ToArray() is not [{ Kind: "assignment" } assignment]
                                                         || assignment.Get("left") is not { Kind: "identifier" } name
                                                         || assignment.Find("right") is not { } right
                                                         || m_globals[name.Text] is not { AssignmentCount: 1 } variable
                                                         || ReadFixed(right) is not { } value)
                continue;
            m_fixed.Add(name.Text, new FixedSymbol(name.Text, value, position));
        }
    }

    // A function and a variable exist from their statement on. So everything that a call can reach must be above it.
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
                if (function.Reads.FirstOrDefault(variable => variable.Position > call.Position) is { } late)
                    throw new ScriptCompileException($"'{function.Name}' needs the variable '{late.Name}', which gets its value further down.", call.Location);
                foreach (var next in function.Calls.Where(seen.Add))
                    waiting.Enqueue(next);
            }
        }
    }

    private void ReadFunction(FunctionSymbol symbol)
    {
        var at = symbol.Function.Location;
        var statements = symbol.Declaration.Get("body").Parts.ToArray();
        var returns = VariableFinder.FindReturns(statements);
        m_function = symbol;
        m_hasResult = returns.Any(node => node.Parts.Any(value => value.Kind != "none")) || symbol.Result?.Kind is not null;

        m_variables = [];
        for (var i = 0; i < symbol.Parameters.Count; i++)
            m_variables.Add(symbol.Parameters[i].Name, new VariableSymbol(symbol.Function.Parameters[i], symbol.Parameters[i].Hint) { AssignmentCount = 1 });
        VariableFinder.Find(statements, m_variables);

        List<Statement> body = [];
        foreach (var statement in statements)
            Read(statement, body);
        // Without a "return" at the end, the caller gets None. If the hint does not allow that, the compiler reports it.
        if (m_hasResult && symbol.Result is not { AllowsNone: false } && Reachability.ReachesEnd(body))
            body.Add(new Return(at, new Nil(at)));

        symbol.Function.Body = body;
        m_function = null;
        m_variables = m_globals;
        m_hasResult = false;
    }

    private Block ReadBlock(SyntaxNode block)
    {
        List<Statement> result = [];
        foreach (var statement in block.Parts)
            Read(statement, result);
        return new Block(block.Location, result);
    }

    private void Read(SyntaxNode statement, List<Statement> result)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw Error(statement, "The code is nested too deeply.");

        var at = statement.Location;
        switch (statement.Kind)
        {
            case "expression_statement":
                ReadExpressionStatement(statement, result);
                break;
            case "pass_statement":
                break;
            case "if_statement":
                result.Add(ReadIf(statement));
                break;
            case "while_statement":
            {
                CheckElse(statement);
                var condition = Condition(statement.Get("condition"));
                result.Add(new Loop(at, condition, ReadLoopBody(statement.Get("body"))));
                break;
            }
            case "for_statement":
                if (statement.Children[0].Kind == "async")
                    throw Error(statement, "'async' is not supported.");
                CheckElse(statement);
                ReadFor(at, statement.Get("left"), statement.Get("right"), name => FindVariable(name)!, () => ReadLoopBody(statement.Get("body")), result);
                break;
            case "break_statement":
                result.Add(m_loops > 0 ? new Break(at) : throw Error(statement, "There is no loop here."));
                break;
            case "continue_statement":
                result.Add(m_loops > 0 ? new Continue(at) : throw Error(statement, "There is no loop here."));
                break;
            case "return_statement":
                result.Add(ReadReturn(statement));
                break;
            case "import_statement":
                ReadImport(statement);
                break;
            case "function_definition":
                throw Error(statement, "A function can only be declared outside of all blocks and other functions.");
            default:
                throw Unsupported(statement);
        }
    }

    private static void CheckElse(SyntaxNode loop)
    {
        if (loop.Find("alternative") is { } otherwise)
            throw Error(otherwise, "'else' of a loop is not supported.");
    }

    private void ReadImport(SyntaxNode statement)
    {
        foreach (var module in statement.Parts)
            if (module is not { Kind: "dotted_name", Text: "sys" })
                throw Error(module, $"'{module.Text}' cannot be imported, only 'sys' for sys.exit. Functions of the application are hooks.");
        if (m_function is not null)
            throw Error(statement, "'import' is only supported outside of functions.");
        m_hasSys = true;
    }

    private Return ReadReturn(SyntaxNode statement)
    {
        var at = statement.Location;
        if (m_function is null)
            throw Error(statement, "'return' is only possible in a function; use exit(n) for an exit code.");
        if (statement.Parts.FirstOrDefault() is not { } node)
        {
            if (m_function.Result is { AllowsNone: false } hint)
                throw Error(statement, $"'{m_function.Name}' has to return {Indefinite(hint.Text)}.");
            return new Return(at, m_hasResult ? new Nil(at) : null);
        }

        var value = Value(node);
        if (m_function.Result is { IsNone: true } && value is not Nil)
            throw Error(statement, $"'{m_function.Name}' is declared without a result.");
        if (value is Nil && m_function.Result is { AllowsNone: false } result)
            throw Error(statement, $"'{m_function.Name}' has to return {Indefinite(result.Text)}, not None.");
        return new Return(at, m_hasResult ? value : null);
    }

    private static string Indefinite(string type) => type.StartsWith("int", StringComparison.Ordinal) ? $"an {type}" : $"a {type}";

    private void ReadExpressionStatement(SyntaxNode statement, List<Statement> result)
    {
        var parts = statement.Parts.ToArray();
        if (parts.Length != 1 || statement.Children.Any(child => child.Kind == ","))
            throw Error(statement, "A tuple is not supported.");

        switch (parts[0].Kind)
        {
            case "assignment":
                ReadAssignment(parts[0], result);
                break;
            case "augmented_assignment":
                ReadChange(parts[0], result);
                break;
            case "call":
                result.AddRange(ReadCall(parts[0]).Statements);
                break;
            // A text that describes the script or a function.
            case "string" or "concatenated_string" when Value(parts[0]) is Constant:
                break;
            default:
                result.Add(new Evaluate(statement.Location, Value(parts[0])));
                break;
        }
    }

    private void ReadAssignment(SyntaxNode assignment, List<Statement> result)
    {
        List<SyntaxNode> targets = [];
        SyntaxNode? right = assignment;
        while (right is { Kind: "assignment" })
        {
            if (right.Find("type") is not null && (targets.Count > 0 || right.Get("left").Kind != "identifier" || right.Find("right") is { Kind: "assignment" }))
                throw Error(right.Get("type"), "A type hint is only supported for a single variable.");
            targets.Add(right.Get("left"));
            right = right.Find("right");
        }

        // Only a type hint, which VariableFinder has read.
        if (right is null)
            return;
        if (right.Kind == "augmented_assignment")
            throw Error(right, $"'{right.Get("operator").Text}' is not expected here.");

        var at = assignment.Location;
        if (targets.All(target => ElementsOf(target) is null))
        {
            var value = Value(right);
            var kept = targets.Count == 1 && targets[0].Kind == "identifier" ? () => value : Keep(value, result);
            foreach (var target in targets)
                result.Add(new Evaluate(at, Assign(target, kept())));
            return;
        }

        // Everything is evaluated before the first assignment, so that "a, b = b, a" works.
        var values = right.Kind is "expression_list" or "tuple"
            ? right.Parts.Select(value => Keep(Value(value), result)).ToArray()
            : throw Error(right, "Only as many values as there are variables can be taken apart, such as a, b = b, a.");
        foreach (var target in targets)
        {
            var names = ElementsOf(target) ?? throw Error(right, "A tuple is not supported.");
            if (names.Length != values.Length)
                throw Error(target, $"The number of variables ({names.Length}) and of values ({values.Length}) differs.");
            for (var i = 0; i < names.Length; i++)
                result.Add(new Evaluate(at, Assign(names[i], values[i]())));
        }
    }

    private static SyntaxNode[]? ElementsOf(SyntaxNode target)
        => target.Kind is "pattern_list" or "tuple_pattern" or "list_pattern" ? [.. target.Parts] : null;

    private Expression Assign(SyntaxNode target, Expression value)
    {
        var at = target.Location;
        switch (target.Kind)
        {
            case "identifier":
            {
                var variable = FindVariable(NameOf(target))!;
                CheckNone(target, value, variable.Hint, target.Text);
                return new Assignment(at, variable.Variable, value);
            }
            case "subscript":
            {
                // The value comes first in Python, and it could change the list.
                List<Expression> effects = [];
                var kept = Keep(value, effects);
                var list = Keep(Value(target.Get("value")), effects);
                var change = new SetElement(at, list(), Index(list, Subscript(target)), kept());
                return effects.Count == 0 ? change : new Sequence(at, effects, change);
            }
            case "attribute":
                throw Error(target, "Objects are not supported.");
            default:
                throw Unsupported(target);
        }
    }

    private void ReadChange(SyntaxNode node, List<Statement> result)
    {
        var at = node.Location;
        var target = node.Get("left");
        var symbol = node.Get("operator").Text[..^1];
        switch (target.Kind)
        {
            case "identifier":
            {
                var variable = FindVariable(NameOf(target))!.Variable;
                result.Add(new Evaluate(at, new Assignment(at, variable, Calculate(node, symbol, new VariableValue(target.Location, variable), node.Get("right")))));
                break;
            }
            case "subscript":
            {
                var list = Keep(Value(target.Get("value")), result);
                var index = Keep(Subscript(target), result);
                var element = new Element(target.Location, list(), Index(list, index()));
                var value = Keep(Calculate(node, symbol, element, node.Get("right")), result);
                result.Add(new Evaluate(at, new SetElement(at, list(), Index(list, index()), value())));
                break;
            }
            default:
                throw Error(target, "This cannot be changed.");
        }
    }

    /// <summary>Evaluates something now, for an expression that is used later.</summary>
    private static Func<Expression> Keep(Expression value, List<Statement> before, ValueKind? kind = null)
    {
        List<Expression> effects = [];
        var kept = Keep(value, effects, kind);
        before.AddRange(effects.Select(effect => new Evaluate(value.Location, effect)));
        return kept;
    }

    private static Func<Expression> Keep(Expression value, List<Expression> before, ValueKind? kind = null)
    {
        // Constants need no slot, and an integer one can still become a float.
        if (value is Constant or Nil && (kind is null || value is Constant constant && constant.ValueKind == kind))
            return () => value with { };

        var variable = new Variable(null, kind);
        before.Add(new Assignment(value.Location, variable, value));
        return () => new VariableValue(value.Location, variable);
    }

    private If ReadIf(SyntaxNode branch)
    {
        List<(SyntaxNode Node, Expression Condition, Block Then)> branches = [(branch, Condition(branch.Get("condition")), ReadBlock(branch.Get("consequence")))];
        Statement? last = null;
        foreach (var clause in branch.Parts)
            if (clause.Kind == "elif_clause")
                branches.Add((clause, Condition(clause.Get("condition")), ReadBlock(clause.Get("consequence"))));
            else if (clause.Kind == "else_clause")
                last = ReadBlock(clause.Get("body"));

        for (var i = branches.Count - 1; i > 0; i--)
            last = new If(branches[i].Node.Location, branches[i].Condition, branches[i].Then, last);
        return new If(branch.Location, branches[0].Condition, branches[0].Then, last);
    }

    private Block ReadLoopBody(SyntaxNode body)
    {
        m_loops++;
        var result = ReadBlock(body);
        m_loops--;
        return result;
    }

    /// <summary>Reads "for ... in ...", also in a list comprehension.</summary>
    /// <param name="at">Where it is.</param>
    /// <param name="target">The variable.</param>
    /// <param name="source">What it goes through.</param>
    /// <param name="findVariable">Finds the variable, after the source was read.</param>
    /// <param name="readBody">Reads what is repeated.</param>
    /// <param name="result">Gets the loop.</param>
    private void ReadFor(CodeLocation at, SyntaxNode target, SyntaxNode source, Func<string, VariableSymbol> findVariable, Func<Statement> readBody,
        List<Statement> result)
    {
        if (target.Kind != "identifier")
            throw target.Kind is "subscript" or "attribute" ? Error(target, "The variable of a loop must be a name.") : Unsupported(target);
        if (source is { Kind: "call" } call && call.Get("function") is { Kind: "identifier", Text: "range" } && Find("range") is null)
        {
            ReadRange(at, target, call, findVariable, readBody, result);
            return;
        }

        var list = Keep(Value(source), result);
        var item = findVariable(NameOf(target)).Variable;
        var index = new Variable(null);
        result.Add(Set(at, index, Integer(at, 0)));
        var hasNext = new Comparison(at, ComparisonOperator.Less, "<", new VariableValue(at, index), new Length(source.Location, list()));
        var element = Set(at, item, new Element(at, list(), new VariableValue(at, index)));
        result.Add(new Loop(at, hasNext, new Block(at, [element, readBody()]), new Evaluate(at, new Step(at, index, true, true, "++"))));
    }

    private void ReadRange(CodeLocation at, SyntaxNode target, SyntaxNode call, Func<string, VariableSymbol> findVariable, Func<Statement> readBody,
        List<Statement> result)
    {
        var arguments = Arguments(call);
        if (arguments.Count is 0 or > 3)
            throw Error(call, "range takes the end, or the start, the end and the step.");

        var first = arguments.Count == 1 ? Integer(at, 0) : Value(arguments[0]);
        var counter = new Variable(null, ValueKind.Integer);
        result.Add(Set(at, counter, first));
        var last = Keep(Value(arguments.Count == 1 ? arguments[0] : arguments[1]), result, ValueKind.Integer);
        var step = Keep(arguments.Count == 3 ? Value(arguments[2]) : Integer(at, 1), result, ValueKind.Integer);
        VariableValue Counter() => new(at, counter);
        Comparison UpTo() => new(at, ComparisonOperator.Less, "<", Counter(), last());
        Comparison DownTo() => new(at, ComparisonOperator.Greater, ">", Counter(), last());

        Expression condition;
        if (step() is Constant { Value: { IsInteger: true } known })
        {
            condition = known.AsInteger().Sign switch
            {
                > 0 => UpTo(),
                < 0 => DownTo(),
                _ => throw Error(arguments[2], "The step of a loop cannot be 0.")
            };
        }
        else
        {
            result.Add(new If(at, new Comparison(at, ComparisonOperator.Equal, "==", step(), Integer(at, 0)), new Fail(at, ErrorCodes.VM2043_LoopStepIsZero), null));
            condition = new Logical(at, false,
                new Logical(at, true, new Comparison(at, ComparisonOperator.Greater, ">", step(), Integer(at, 0)), UpTo()),
                new Logical(at, true, new Comparison(at, ComparisonOperator.Less, "<", step(), Integer(at, 0)), DownTo()));
        }

        // The variable of the source is a copy, because the body may change it, and it keeps its last value.
        var variable = findVariable(NameOf(target)).Variable;
        result.Add(new Loop(at, condition, new Block(at, [Set(at, variable, Counter()), readBody()]),
            Set(at, counter, new Binary(at, BinaryOperator.Add, "+", Counter(), step()))));
    }

    private static Evaluate Set(CodeLocation at, Variable variable, Expression value) => new(at, new Assignment(at, variable, value));

    /// <returns>A variable of a comprehension or of this function, a function, or <c>null</c>.</returns>
    private Symbol? Find(string name) => FindVariable(name) ?? (Symbol?)m_functions.GetValueOrDefault(name);

    private VariableSymbol? FindVariable(string name)
    {
        foreach (var scope in m_scopes)
            if (scope.TryGetValue(name, out var symbol))
                return symbol;
        return m_variables.GetValueOrDefault(name);
    }

    private static string NameOf(SyntaxNode identifier)
        => Words.IsKeyword(identifier.Text) ? throw Error(identifier, $"'{identifier.Text}' cannot be a name.") : identifier.Text;

    private static void CheckNone(SyntaxNode node, Expression? value, TypeHint? hint, string name)
    {
        if (value is Nil && hint is { AllowsNone: false })
            throw Error(node, $"'{name}' is declared as {hint.Text}, so it cannot be None. Write '{hint.Text} | None' to allow it.");
        if (value is not (null or Nil) && hint is { IsNone: true })
            throw Error(node, $"'{name}' is declared as None, so it cannot have a value.");
    }

    private static ScriptCompileException Unsupported(SyntaxNode node) => Error(node, $"{Words.DescribeExpression(node.Kind)} is not supported.");

    private static ScriptCompileException Error(SyntaxNode node, string message) => new(message, node.Location);
}
