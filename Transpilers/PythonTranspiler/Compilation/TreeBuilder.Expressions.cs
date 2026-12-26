using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using Cryptex.Compiler;
using Cryptex.Compiler.Tree;
using Cryptex.VM.Execution;
using Cryptex.VM.Hooks;

namespace PythonTranspiler.Compilation;

internal sealed partial class TreeBuilder
{
    // Up to this one, a power is written as multiplications, which floats can do as well.
    private const int HIGHEST_FLOAT_EXPONENT = 100;

    // As many digits as a float of Python always has. It also starts to write an exponent there.
    private static readonly TextStyle s_style = new("True", "False", "None", 16, 16);

    /// <summary>What a call does.</summary>
    /// <param name="Statements">For a call whose value is not used.</param>
    /// <param name="Value">For one whose value is used. Only one of the two may be used.</param>
    private readonly record struct CallParts(IReadOnlyList<Statement> Statements, Expression Value);

    /// <summary>Reads an expression whose value is used.</summary>
    private Expression Value(SyntaxNode node)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw Error(node, "The code is nested too deeply.");

        var at = node.Location;
        switch (node.Kind)
        {
            case "parenthesized_expression":
                return Value(node.Parts.Single());
            case "integer" or "float" or "true" or "false" or "none":
                return ReadConstant(node);
            case "string":
                return Join(at, PartsOf(node));
            case "concatenated_string":
                return Join(at, node.Parts.SelectMany(PartsOf));
            case "identifier":
                return ReadName(node);
            case "unary_operator":
                return ReadUnary(node);
            case "not_operator" or "comparison_operator":
                return Condition(node);
            case "boolean_operator":
            {
                var left = Value(node.Get("left"));
                return new Choice(at, node.Get("operator").Kind == "and", left, Value(node.Get("right"))) { IsEmptyFalse = true };
            }
            case "binary_operator":
                return Calculate(node, node.Get("operator").Text, Value(node.Get("left")), node.Get("right"));
            case "conditional_expression":
            {
                var parts = node.Parts.ToArray();
                var condition = Condition(parts[1]);
                return new Conditional(at, condition, Value(parts[0]), Value(parts[2]));
            }
            case "list":
                return new NewList(at, [.. node.Parts.Select(Value)]);
            case "list_comprehension":
                return ReadComprehension(node);
            case "subscript":
                return ReadSubscript(node);
            case "call":
                return ReadCall(node).Value;
            case "attribute":
                throw Error(node, $"'{node.Text}' is not supported here.");
            default:
                throw Unsupported(node);
        }
    }

    /// <summary>Reads an expression that is only tested.</summary>
    private Expression Condition(SyntaxNode node)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw Error(node, "The code is nested too deeply.");

        var at = node.Location;
        switch (node.Kind)
        {
            case "parenthesized_expression":
                return Condition(node.Parts.Single());
            case "not_operator":
                return new Not(at, Condition(node.Get("argument")));
            case "comparison_operator":
                return ReadComparison(node);
            case "boolean_operator":
            {
                var left = Condition(node.Get("left"));
                return new Logical(at, node.Get("operator").Kind == "and", left, Condition(node.Get("right")));
            }
            // So that the compiler sees that "while True" has no end.
            case "true":
                return ReadConstant(node);
            default:
                return IsTrue(at, Value(node));
        }
    }

    private static IsTruthy IsTrue(CodeLocation at, Expression value) => new(at, value) { IsEmptyFalse = true };

    private static Expression ReadConstant(SyntaxNode node)
    {
        var at = node.Location;
        return node.Kind switch
        {
            "integer" => Integer(at, LiteralReader.ReadInteger(node)),
            "float" => new Constant(at, VMValue.FromFloat(LiteralReader.ReadFloat(node)), ValueKind.Float),
            "none" => new Nil(at),
            _ => new Constant(at, VMValue.FromInteger(node.Kind == "true" ? 1 : 0), ValueKind.Boolean)
        };
    }

    private static Constant Integer(CodeLocation at, BigInteger value) => new(at, VMValue.FromInteger(value), ValueKind.Integer);

    private static Constant String(CodeLocation at, string text) => new(at, VMValue.FromString(text), ValueKind.String);

    private static Expression Negate(CodeLocation at, Expression value) => value switch
    {
        Constant { Value: { IsInteger: true } number } constant when constant.ValueKind == ValueKind.Integer => Integer(at, -number.AsInteger()),
        Constant { Value: { IsFloat: true } number } => new Constant(at, VMValue.FromFloat(-number.AsFloat()), ValueKind.Float),
        _ => new Unary(at, UnaryOperator.Negate, "-", value)
    };

    /// <summary>Reads a string without values in it.</summary>
    private static Constant ReadString(SyntaxNode node) => String(node.Location, string.Concat(PartsOf(node).Select(part => part.Text)));

    private static IEnumerable<LiteralReader.Part> PartsOf(SyntaxNode node)
        => node.Kind == "string" ? LiteralReader.ReadString(node) : throw Unsupported(node);

    private Expression Join(CodeLocation at, IEnumerable<LiteralReader.Part> parts)
    {
        Expression? result = null;
        var text = new StringBuilder();
        foreach (var part in parts)
        {
            if (part.Value is null)
            {
                text.Append(part.Text);
                continue;
            }

            AddText();
            Add(TextOf(part.Value.Location, Value(part.Value)));
        }

        if (text.Length > 0 || result is null)
            AddText();
        return result!;

        void AddText()
        {
            if (text.Length > 0 || result is null)
                Add(String(at, text.ToString()));
            text.Clear();
        }

        void Add(Expression value) => result = result is null ? value : new Binary(at, BinaryOperator.AddOrConcatenate, "+", result, value);
    }

    private static Text TextOf(CodeLocation at, Expression value) => new(at, value, s_style, false);

    private Expression ReadName(SyntaxNode node)
    {
        var at = node.Location;
        var name = NameOf(node);
        switch (Find(name))
        {
            case VariableSymbol variable:
                return new VariableValue(at, variable.Variable);
            case FunctionSymbol:
                throw Error(node, $"'{name}' is a function, which can only be called.");
        }

        if (name == "__name__" && !m_globals.ContainsKey(name))
            return String(at, "__main__");
        if (m_function is null || !m_globals.ContainsKey(name))
            throw Error(node, $"There is no variable '{name}'.");
        if (!m_fixed.TryGetValue(name, out var constant))
            throw Error(node, $"'{name}' is declared outside of the function. It can only be used there if it gets a value once, "
                              + "and that value is written directly, such as 5; pass others as an argument.");
        m_function.Reads.Add(constant);
        return constant.Value with { Location = at };
    }

    private Expression ReadUnary(SyntaxNode node)
    {
        var at = node.Location;
        var symbol = node.Get("operator").Text;
        var value = Value(node.Get("argument"));
        return symbol switch
        {
            "-" => Negate(at, value),
            "+" => new Unary(at, UnaryOperator.Plus, symbol, value),
            _ => new Unary(at, UnaryOperator.BitwiseNot, symbol, value)
        };
    }

    private Expression Calculate(SyntaxNode node, string symbol, Expression left, SyntaxNode rightNode)
    {
        var at = node.Location;
        // "[0] * 5" is the usual way to make a list with a fixed size.
        if (symbol == "*" && left is NewList { Elements: [var element] })
            return Repeat(at, element, Value(rightNode));

        var right = Value(rightNode);
        return symbol switch
        {
            "+" => Make(BinaryOperator.AddOrConcatenate),
            "-" => Make(BinaryOperator.Subtract),
            "*" => Make(BinaryOperator.Multiply),
            "/" => Make(BinaryOperator.DivideToFloat),
            "//" => Make(BinaryOperator.FloorDivide),
            "%" => Make(BinaryOperator.FloorRemainder),
            "**" => Power(at, left, right),
            "&" => Make(BinaryOperator.And),
            "|" => Make(BinaryOperator.Or),
            "^" => Make(BinaryOperator.Xor),
            "<<" => Make(BinaryOperator.ShiftLeft),
            ">>" => Make(BinaryOperator.ShiftRight),
            _ => throw Error(node, $"'{symbol}' is not supported.")
        };

        Binary Make(BinaryOperator op) => new(at, op, symbol, left, right);
    }

    private static Sequence Repeat(CodeLocation at, Expression element, Expression count)
    {
        // The element is evaluated once and before the count. A count below 0 gives an empty list.
        List<Expression> effects = [];
        var kept = Keep(element, effects);
        var number = Keep(count, effects);
        var positive = new Conditional(at, new Comparison(at, ComparisonOperator.Less, "*", number(), Integer(at, 0)), Integer(at, 0), number());
        return new Sequence(at, effects, new FilledList(at, positive, kept()));
    }

    private static Expression Power(CodeLocation at, Expression number, Expression exponent)
    {
        if (exponent is not Constant { Value: { IsInteger: true } value } constant || constant.ValueKind != ValueKind.Integer)
            return new Binary(at, BinaryOperator.Power, "**", number, exponent);
        if (value.AsInteger().Sign < 0)
            throw new ScriptCompileException("A negative exponent is not supported; write 1 / x ** n.", exponent.Location);
        if (value.AsInteger() > HIGHEST_FLOAT_EXPONENT)
            return new Binary(at, BinaryOperator.Power, "**", number, exponent);

        var count = (int)value.AsInteger();
        // These keep the kind of the number, and stop the script if it is None.
        if (count == 0)
            return new Binary(at, BinaryOperator.Add, "**", new Binary(at, BinaryOperator.Multiply, "**", number, Integer(at, 0)), Integer(at, 1));
        if (count == 1)
            return new Binary(at, BinaryOperator.Add, "**", number, Integer(at, 0));

        var variable = new Variable(null);
        Expression result = new VariableValue(at, variable);
        for (var bit = BitOperations.Log2((uint)count) - 1; bit >= 0; bit--)
        {
            var square = new Variable(null);
            result = new Sequence(at, [new Assignment(at, square, result)], Multiply(new VariableValue(at, square), new VariableValue(at, square)));
            if ((count >> bit & 1) != 0)
                result = Multiply(result, new VariableValue(at, variable));
        }

        return new Sequence(at, [new Assignment(at, variable, number)], result);

        Binary Multiply(Expression left, Expression right) => new(at, BinaryOperator.Multiply, "**", left, right);
    }

    // "a < b < c" is "a < b and b < c", but b is only evaluated once.
    private Expression ReadComparison(SyntaxNode node)
    {
        var at = node.Location;
        var values = node.Children.Where(child => child.Field != "operators").ToArray();
        var operators = node.Children.Where(child => child.Field == "operators").ToArray();
        // From the left, so that errors come in the order of the source. Combined from the right.
        List<Expression> tests = [];
        var left = Value(values[0]);
        for (var i = 0; i < operators.Length; i++)
        {
            var right = Value(values[i + 1]);
            Expression? next = null;
            if (i + 1 < operators.Length)
            {
                if (right is Constant or Nil)
                {
                    next = right with { };
                }
                else
                {
                    var middle = new Variable(null);
                    right = new Assignment(right.Location, middle, right);
                    next = new VariableValue(right.Location, middle);
                }
            }

            tests.Add(Compare(operators[i], operators.Length == 1 ? at : operators[i].Location, left, right));
            left = next!;
        }

        var result = tests[^1];
        for (var i = tests.Count - 2; i >= 0; i--)
            result = new Logical(at, true, tests[i], result);
        return result;
    }

    private static Expression Compare(SyntaxNode node, CodeLocation at, Expression left, Expression right)
    {
        var symbol = string.Join(' ', node.Children.Count > 0 ? node.Children.Select(word => word.Text) : [node.Text]);
        switch (symbol)
        {
            case "is" or "is not":
                if (right is not Nil && left is not Nil)
                    throw Error(node, $"'{symbol}' is only supported with None; write '{(symbol == "is" ? "==" : "!=")}'.");
                return TestNone(symbol == "is");
            case "==" or "!=" when right is Nil || left is Nil:
                return TestNone(symbol == "==");
        }

        return new Comparison(at, symbol switch
        {
            "==" => ComparisonOperator.Equal,
            "!=" => ComparisonOperator.NotEqual,
            "<" => ComparisonOperator.Less,
            "<=" => ComparisonOperator.LessOrEqual,
            ">" => ComparisonOperator.Greater,
            ">=" => ComparisonOperator.GreaterOrEqual,
            "<>" => throw Error(node, "Python 3 has no operator '<>'. Write '!='."),
            _ => throw Error(node, $"'{symbol}' is not supported.")
        }, symbol, left, right);

        Expression TestNone(bool isNone)
        {
            var test = new IsNil(at, right is Nil ? left : right);
            return isNone ? test : new Not(at, test);
        }
    }

    private Compound ReadComprehension(SyntaxNode node)
    {
        var at = node.Location;
        var list = new Variable(null);
        List<Statement> result = [Set(at, list, new NewList(at, []))];
        var clauses = node.Parts.Skip(1).ToArray();
        // A loop outside of the brackets cannot be left from here, but there is no statement that could do it either.
        m_scopes.Push([]);
        ReadClauses(0, result);
        m_scopes.Pop();
        return new Compound(at, result, new VariableValue(at, list));

        void ReadClauses(int index, List<Statement> statements)
        {
            if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
                throw Error(node, "The code is nested too deeply.");

            if (index == clauses.Length)
            {
                var value = Value(node.Get("body"));
                statements.Add(new Evaluate(value.Location, new Append(value.Location, new VariableValue(at, list), value)));
                return;
            }

            var clause = clauses[index];
            if (clause.Kind == "if_clause")
            {
                List<Statement> then = [];
                var condition = Condition(clause.Parts.Single());
                ReadClauses(index + 1, then);
                statements.Add(new If(clause.Location, condition, new Block(clause.Location, then), null));
                return;
            }

            if (clause.Kind != "for_in_clause")
                throw Unsupported(clause);
            if (clause.Children[0].Kind == "async")
                throw Error(clause, "'async' is not supported.");
            if (clause.Children.Any(child => child.Kind == ","))
                throw Error(clause, "A tuple is not supported.");
            ReadFor(clause.Location, clause.Get("left"), clause.Get("right"), AddVariable, () =>
            {
                List<Statement> body = [];
                ReadClauses(index + 1, body);
                return new Block(clause.Location, body);
            }, statements);
        }

        VariableSymbol AddVariable(string name) => m_scopes.Peek()[name] = new VariableSymbol(new Variable(name), null);
    }

    private static SyntaxNode SubscriptNode(SyntaxNode node)
    {
        var positions = node.Parts.Skip(1).ToArray();
        return positions.Length == 1 && node.Children.All(child => child.Kind != ",")
            ? positions[0]
            : throw Error(node, "Only one position is supported.");
    }

    private Expression Subscript(SyntaxNode node)
        => SubscriptNode(node) is { Kind: not "slice" } position ? Value(position) : throw Error(node, "A slice cannot be changed.");

    private Expression ReadSubscript(SyntaxNode node)
    {
        var at = node.Location;
        var value = Value(node.Get("value"));
        var position = SubscriptNode(node);
        if (position.Kind != "slice")
        {
            List<Expression> effects = [];
            var list = value is VariableValue ? () => value with { } : Keep(value, effects);
            var element = new Element(at, list(), Index(list, Value(position)));
            return effects.Count == 0 ? element : new Sequence(at, effects, element);
        }

        Expression?[] bounds = [null, null, null];
        var index = 0;
        foreach (var part in position.Children)
            if (part.Kind == ":")
                index++;
            else
                bounds[index] = index < 2 ? Value(part) : throw Error(part, "The step of a slice is not supported.");
        return new Slice(at, value, bounds[0] ?? new Nil(at), bounds[1] ?? new Nil(at));
    }

    // A negative index counts from the end.
    private static Expression Index(Func<Expression> list, Expression index)
    {
        var at = index.Location;
        if (index is Constant { Value: { IsInteger: true } value } constant && constant.ValueKind == ValueKind.Integer)
            return value.AsInteger().Sign >= 0 ? index : new Binary(at, BinaryOperator.Add, "[]", new Length(at, list()), index);

        var kept = new Variable(null, ValueKind.Integer);
        VariableValue Position() => new(at, kept);
        return new Sequence(at, [new Assignment(at, kept, index)],
            new Conditional(at, new Comparison(at, ComparisonOperator.Less, "[]", Position(), Integer(at, 0)),
                new Binary(at, BinaryOperator.Add, "[]", Position(), new Length(at, list())), Position()));
    }

    /// <summary>The arguments of a call, without those that have a name.</summary>
    private static IReadOnlyList<SyntaxNode> Arguments(SyntaxNode call, string? allowedName = null)
    {
        var list = call.Get("arguments");
        if (list.Kind != "argument_list")
            throw Unsupported(list);

        List<SyntaxNode> result = [];
        var hasName = false;
        foreach (var argument in list.Parts)
            if (argument.Kind == "keyword_argument")
            {
                if (hasName || argument.Get("name").Text != allowedName)
                    throw Error(argument, "An argument with its name is not supported.");
                hasName = true;
            }
            else
            {
                result.Add(hasName ? throw Error(argument, "An argument without a name cannot follow after one with a name.") : argument);
            }

        return result;
    }

    private CallParts ReadCall(SyntaxNode call)
    {
        var at = call.Location;
        var function = call.Get("function");
        switch (function.Kind)
        {
            case "identifier":
            {
                var name = NameOf(function);
                return Find(name) switch
                {
                    FunctionSymbol symbol => ReadCall(call, symbol),
                    null when !m_globals.ContainsKey(name) => ReadBuiltIn(call, name),
                    _ => throw Error(call, $"'{name}' is not a function.")
                };
            }
            case "attribute":
                break;
            default:
                throw Error(call, "Only functions with a name and hooks can be called.");
        }

        var target = function.Get("object");
        var method = function.Get("attribute").Text;
        if (target.Kind == "identifier" && Find(target.Text) is null && !m_globals.ContainsKey(target.Text))
        {
            if (target.Text == "sys" && method == "exit")
                return m_hasSys ? ReadExit(call, "sys.exit") : throw Error(call, "'import sys' is missing.");

            var path = $"{target.Text}::{method}";
            if (m_hooks.Find(path) is not { } hook)
                throw Error(call, $"There is no variable or hook '{target.Text}.{method}'. Hooks are declared with a comment: # hook {path}(int) -> int");
            var value = new HookCall(at, hook, [.. Arguments(call).Select(Value)]);
            return Of(value);
        }

        return ReadMethod(call, target, method);
    }

    private static CallParts Of(Expression value) => new([new Evaluate(value.Location, value)], value);

    private static CallParts WithoutResult(CodeLocation at, params Statement[] statements) => new(statements, new Compound(at, statements, new Nil(at)));

    private CallParts ReadCall(SyntaxNode call, FunctionSymbol symbol)
    {
        var at = call.Location;
        if (m_function is null)
            m_calls.Add(new CallFromOutside(symbol, m_position, at));
        else
            m_function.Calls.Add(symbol);

        List<Expression> values = [];
        foreach (var argument in Arguments(call))
        {
            var value = Value(argument);
            if (values.Count < symbol.Parameters.Count)
                CheckNone(argument, value, symbol.Parameters[values.Count].Hint, symbol.Parameters[values.Count].Name);
            values.Add(value);
        }

        while (values.Count < symbol.Parameters.Count && symbol.Parameters[values.Count].Default is { } standard)
            values.Add(standard with { Location = at });
        var result = new Call(at, symbol.Function, values);
        return HasResult(symbol) ? Of(result) : WithoutResult(at, new Evaluate(at, result));
    }

    private static bool HasResult(FunctionSymbol symbol)
        => symbol.Result?.Kind is not null || VariableFinder.FindReturns(symbol.Declaration.Get("body").Parts).Any(node => node.Parts.Any(value => value.Kind != "none"));

    private CallParts ReadBuiltIn(SyntaxNode call, string name)
    {
        var at = call.Location;
        if (name == "print")
            return ReadPrint(call);
        if (name == "exit")
            return ReadExit(call, name);

        var arguments = Arguments(call);
        switch (name)
        {
            case "len" when arguments.Count == 1:
                return Of(new Length(at, Value(arguments[0])));
            case "str" when arguments.Count == 1:
                return Of(TextOf(at, Value(arguments[0])));
            case "int" when arguments.Count == 1:
                return Of(new Conversion(at, Value(arguments[0]), ValueKind.Integer));
            case "float" when arguments.Count == 1:
                return Of(new Conversion(at, Value(arguments[0]), ValueKind.Float));
            case "bool" when arguments.Count == 1:
                return Of(Condition(arguments[0]));
            case "abs" when arguments.Count == 1:
            {
                List<Expression> effects = [];
                var number = Keep(Value(arguments[0]), effects);
                return Of(new Sequence(at, effects, new Conditional(at, new Comparison(at, ComparisonOperator.Less, "abs", number(), Integer(at, 0)), Negate(at, number()), number())));
            }
            case "min" or "max" when arguments.Count >= 2:
                return Of(ReadExtreme(at, name, arguments));
            case "min" or "max":
                throw Error(call, $"{name} is only supported with two or more values.");
            case "len" or "str" or "int" or "float" or "bool" or "abs":
                throw Error(call, $"{name} takes one value.");
            case "range":
                throw Error(call, "range is only supported as 'for i in range(n)'.");
            default:
                throw Error(call, $"There is no function '{name}'.");
        }
    }

    private Sequence ReadExtreme(CodeLocation at, string name, IReadOnlyList<SyntaxNode> arguments)
    {
        List<Expression> effects = [];
        var values = arguments.Select(argument => Keep(Value(argument), effects)).ToArray();
        // The first one of several that are equal.
        var op = name == "min" ? ComparisonOperator.Less : ComparisonOperator.Greater;
        var result = new Variable(null);
        effects.Add(new Assignment(at, result, values[0]()));
        foreach (var value in values.Skip(1))
            effects.Add(new Assignment(at, result, new Conditional(at, new Comparison(at, op, name, value(), new VariableValue(at, result)), value(), new VariableValue(at, result))));
        return new Sequence(at, effects, new VariableValue(at, result));
    }

    private CallParts ReadPrint(SyntaxNode call)
    {
        var at = call.Location;
        var separator = " ";
        if (call.Get("arguments").Parts.FirstOrDefault(argument => argument.Kind == "keyword_argument" && argument.Get("name").Text == "sep") is { } named)
            separator = ReadFixed(named.Get("value")) switch
            {
                Constant { Value: { IsString: true } text } => text.AsString(),
                Nil => separator,
                _ => throw Error(named, "'sep' must be a text that is written directly.")
            };

        Expression? result = null;
        foreach (var argument in Arguments(call, "sep"))
        {
            var text = TextOf(argument.Location, Value(argument));
            result = result is null ? text : Combine(separator.Length == 0 ? result : Combine(result, String(at, separator)), text);
        }

        return WithoutResult(at, new Print(at, result ?? String(at, "")));

        Binary Combine(Expression left, Expression right) => new(at, BinaryOperator.AddOrConcatenate, "print", left, right);
    }

    private static CallParts ReadExit(SyntaxNode call, string name)
    {
        var arguments = Arguments(call);
        var code = arguments.Count switch
        {
            0 => BigInteger.Zero,
            1 when ReadFixed(arguments[0]) is Constant { Value: { IsInteger: true } value } => value.AsInteger(),
            1 when ReadFixed(arguments[0]) is Nil => BigInteger.Zero,
            _ => throw Error(call, $"{name} takes one whole number that is written directly.")
        };
        return WithoutResult(call.Location, new Exit(call.Location, code));
    }

    private CallParts ReadMethod(SyntaxNode call, SyntaxNode target, string method)
    {
        var at = call.Location;
        if (method is not ("append" or "pop" or "insert"))
            throw Error(call, $"The method '{method}' is not supported.");

        List<Expression> effects = [];
        var list = Keep(Value(target), effects);
        var arguments = Arguments(call);
        switch (method)
        {
            case "append" when arguments.Count == 1:
                return WithoutResult(at, [.. Evaluated(), new Evaluate(at, new Append(at, list(), Value(arguments[0])))]);
            case "pop" when arguments.Count == 0:
                return Of(new Sequence(at, effects, new RemoveLast(at, list())));
            case "pop" when arguments.Count == 1:
                return Of(new Sequence(at, effects, new RemoveAt(at, list(), Index(list, Value(arguments[0])))));
            case "insert" when arguments.Count == 2:
            {
                // An index outside of the list means the start or the end.
                var index = new Variable(null, ValueKind.Integer);
                VariableValue Position() => new(at, index);
                effects.Add(new Assignment(at, index, Value(arguments[0])));
                var value = Keep(Value(arguments[1]), effects);
                effects.Add(new Assignment(at, index, new Conditional(at, new Comparison(at, ComparisonOperator.Less, "insert", Position(), Integer(at, 0)),
                    new Binary(at, BinaryOperator.Add, "insert", Position(), new Length(at, list())), Position())));
                effects.Add(new Assignment(at, index, new Conditional(at, new Comparison(at, ComparisonOperator.Less, "insert", Position(), Integer(at, 0)),
                    Integer(at, 0), Position())));
                effects.Add(new Assignment(at, index, new Conditional(at, new Comparison(at, ComparisonOperator.Greater, "insert", Position(), new Length(at, list())),
                    new Length(at, list()), Position())));
                return WithoutResult(at, [.. Evaluated(), new Evaluate(at, new InsertAt(at, list(), Position(), value()))]);
            }
            default:
                throw Error(call, method switch
                {
                    "append" => "append takes one value.",
                    "pop" => "pop takes an index if it is not the end.",
                    _ => "insert takes an index and a value."
                });
        }

        IEnumerable<Statement> Evaluated() => effects.Select(effect => new Evaluate(at, effect));
    }
}
