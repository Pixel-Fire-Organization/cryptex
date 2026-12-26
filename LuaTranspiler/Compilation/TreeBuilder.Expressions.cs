using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Cryptex.Compiler;
using Cryptex.Compiler.Tree;
using Cryptex.VM.Execution;
using Cryptex.VM.Hooks;
using Loretta.CodeAnalysis;
using Loretta.CodeAnalysis.Lua;
using Loretta.CodeAnalysis.Lua.Syntax;

namespace LuaTranspiler.Compilation;

internal sealed partial class TreeBuilder
{
    private const int BITS = 64;
    private const int HIGHEST_EXPONENT = 100;

    // The same as "%.14g" in C, with ".0" for whole numbers.
    private static readonly TextStyle s_style = new("true", "false", "nil", 14, 14);

    /// <summary>Reads an expression whose value is used.</summary>
    private Expression Value(ExpressionSyntax expression)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw Error(expression, "The code is nested too deeply.");

        var at = At(expression);
        switch (expression)
        {
            case ParenthesizedExpressionSyntax inner:
                return Value(inner.Expression);
            case LiteralExpressionSyntax literal:
                return Literal(literal);
            case IdentifierNameSyntax identifier:
                return Name(identifier);
            case UnaryExpressionSyntax unary:
                return ReadUnary(unary);
            case BinaryExpressionSyntax binary:
                return ReadBinary(binary);
            case TableConstructorExpressionSyntax table:
                return ReadTable(table);
            case ElementAccessExpressionSyntax access:
            {
                var list = Value(access.Expression);
                return new Element(at, list, Index(access.KeyExpression)) { IsTable = true };
            }
            case MemberAccessExpressionSyntax access:
                return ReadMember(access);
            case FunctionCallExpressionSyntax or MethodCallExpressionSyntax:
                return ReadCall((PrefixExpressionSyntax)expression)
                       ?? throw Error(expression, "This call has no result.");
            case AnonymousFunctionExpressionSyntax:
                throw Error(expression, "A function cannot be used as a value, only declared as 'local f = function ... end'.");
            case VarArgExpressionSyntax:
                throw Error(expression, "'...' is not supported.");
            default:
                throw Error(expression, $"{Describe(expression)} is not supported.");
        }
    }

    /// <summary>Reads an expression that is only tested.</summary>
    private Expression Condition(ExpressionSyntax expression)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw Error(expression, "The code is nested too deeply.");

        var at = At(expression);
        switch (expression)
        {
            case ParenthesizedExpressionSyntax inner:
                return Condition(inner.Expression);
            case UnaryExpressionSyntax { OperatorToken.Text: "not" } not:
                return new Not(at, Condition(not.Operand));
            case BinaryExpressionSyntax { OperatorToken.Text: "and" or "or" } logical:
            {
                var left = Condition(logical.Left);
                return new Logical(at, logical.OperatorToken.Text == "and", left, Condition(logical.Right));
            }
            default:
            {
                var value = Value(expression);
                return value is Comparison or Not or IsNil ? value : new IsTruthy(at, value);
            }
        }
    }

    private Expression Name(IdentifierNameSyntax identifier)
    {
        var at = At(identifier);
        return Find(identifier.Name) switch
        {
            ConstantSymbol constant => constant.Value with { Location = at },
            VariableSymbol variable when variable.Owner == m_function => new VariableValue(at, variable.Variable),
            VariableSymbol => throw Error(identifier, Outside(identifier.Name)),
            FunctionSymbol => throw Error(identifier, $"'{identifier.Name}' is a function, which can only be called."),
            _ when m_assignedNames.Contains(identifier.Name) => throw Error(identifier, Outside(identifier.Name)),
            _ => throw Error(identifier, $"There is no variable '{identifier.Name}'.")
        };
    }

    private static Expression Literal(LiteralExpressionSyntax literal)
    {
        var at = At(literal);
        switch (literal.Token.Value)
        {
            case string text:
                return new Constant(at, VMValue.FromString(text), ValueKind.String);
            case long integer:
                return Integer(at, integer);
            case double number:
            {
                // Read again, because a decimal keeps digits that a double does not have.
                if (literal.Token.Text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                    throw Error(literal, "A hexadecimal float is not supported.");
                if (!decimal.TryParse(literal.Token.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || (value == 0 && number != 0))
                    throw Error(literal, $"The number {literal.Token.Text} is outside the range of a decimal.");
                return Float(at, value);
            }
        }

        return literal.Token.Kind() switch
        {
            SyntaxKind.NilKeyword => new Nil(at),
            SyntaxKind.TrueKeyword => new Constant(at, VMValue.FromInteger(1), ValueKind.Boolean),
            SyntaxKind.FalseKeyword => new Constant(at, VMValue.FromInteger(0), ValueKind.Boolean),
            _ => throw Error(literal, $"'{literal.Token.Text}' is not supported.")
        };
    }

    private static Constant Integer(CodeLocation at, BigInteger value) => new(at, VMValue.FromInteger(value), ValueKind.Integer);

    private static Constant Float(CodeLocation at, decimal value) => new(at, VMValue.FromFloat(value), ValueKind.Float);

    private static Expression Wrapped(CodeLocation at, Expression value) => new Wrap(at, value, BITS);

    private Expression ReadUnary(UnaryExpressionSyntax unary)
    {
        var at = At(unary);
        var symbol = unary.OperatorToken.Text;
        switch (symbol)
        {
            case "not":
                return new Not(at, Condition(unary.Operand));
            case "-":
                return Value(unary.Operand) switch
                {
                    // The lowest integer has no positive counterpart.
                    Constant { Value: { IsInteger: true } number } constant when constant.ValueKind == ValueKind.Integer && number.AsInteger() != long.MinValue
                        => Integer(at, -number.AsInteger()),
                    Constant { Value: { IsFloat: true } number } => Float(at, -number.AsFloat()),
                    var operand => Wrapped(at, new Unary(at, UnaryOperator.Negate, symbol, operand))
                };
            case "~":
                return new Unary(at, UnaryOperator.BitwiseNot, symbol, Value(unary.Operand));
            case "#":
                return new Length(at, Value(unary.Operand));
            default:
                throw Error(unary, $"Lua has no operator '{symbol}'.");
        }
    }

    private Expression ReadBinary(BinaryExpressionSyntax binary)
    {
        var at = At(binary);
        var symbol = binary.OperatorToken.Text;
        switch (symbol)
        {
            case "^":
                return ReadPower(binary);
            case "==" or "~=":
                return ReadEquality(binary, symbol == "==");
        }

        var left = Value(binary.Left);
        var right = Value(binary.Right);
        return symbol switch
        {
            "+" => Wrapped(at, Calculate(BinaryOperator.Add)),
            "-" => Wrapped(at, Calculate(BinaryOperator.Subtract)),
            "*" => Wrapped(at, Calculate(BinaryOperator.Multiply)),
            "/" => Calculate(BinaryOperator.DivideToFloat),
            // Only the lowest integer divided by -1 does not fit.
            "//" => right is Constant { Value: { IsInteger: true } divisor } && !divisor.AsInteger().Equals(BigInteger.MinusOne)
                ? Calculate(BinaryOperator.FloorDivide)
                : Wrapped(at, Calculate(BinaryOperator.FloorDivide)),
            "%" => Calculate(BinaryOperator.FloorRemainder),
            "&" => Calculate(BinaryOperator.And),
            "|" => Calculate(BinaryOperator.Or),
            "~" => Calculate(BinaryOperator.Xor),
            "<<" => new Shift64(at, left, right),
            ">>" => new Shift64(at, left, right is Constant { Value: { IsInteger: true } count }
                ? Integer(right.Location, -count.AsInteger())
                : new Unary(right.Location, UnaryOperator.Negate, symbol, right)),
            ".." => new Binary(at, BinaryOperator.AddOrJoin, symbol, new Text(left.Location, left, s_style, true), new Text(right.Location, right, s_style, true)),
            "and" or "or" => new Choice(at, symbol == "and", left, right),
            "<" => Compare(ComparisonOperator.Less),
            "<=" => Compare(ComparisonOperator.LessOrEqual),
            ">" => Compare(ComparisonOperator.Greater),
            ">=" => Compare(ComparisonOperator.GreaterOrEqual),
            _ => throw Error(binary, $"Lua has no operator '{symbol}'.{(symbol == "!=" ? " Write '~='." : "")}")
        };

        Binary Calculate(BinaryOperator op) => new(at, op, symbol, left, right);

        Comparison Compare(ComparisonOperator op) => new(at, op, symbol, left, right);
    }

    private Expression ReadEquality(BinaryExpressionSyntax binary, bool isEqual)
    {
        var at = At(binary);
        var left = Value(binary.Left);
        var right = Value(binary.Right);
        if (left is not Nil && right is not Nil)
            return new Comparison(at, isEqual ? ComparisonOperator.Equal : ComparisonOperator.NotEqual, binary.OperatorToken.Text, left, right);

        var test = new IsNil(at, right is Nil ? left : right);
        return isEqual ? test : new Not(at, test);
    }

    // The VM has no power for floats, so it is written as a multiplication.
    private Expression ReadPower(BinaryExpressionSyntax binary)
    {
        var at = At(binary);
        var number = Value(binary.Left);
        if (Value(binary.Right) is not Constant { Value: { IsInteger: true } or { IsFloat: true } } exponent
            || exponent.ValueKind == ValueKind.Boolean
            || (exponent.Value.IsFloat ? exponent.Value.AsFloat() : (decimal)exponent.Value.AsInteger()) is not (>= 0 and <= HIGHEST_EXPONENT and var count)
            || count != decimal.Truncate(count))
            throw Error(binary.Right, $"An exponent must be a whole number from 0 to {HIGHEST_EXPONENT} that is written in the source.");

        var variable = new Variable(null);
        Expression result = Float(at, 1);
        // Only as many multiplications as the exponent has bits, or twice as many.
        for (var bit = 6; bit >= 0; bit--)
        {
            if (result is not Constant)
                result = Square(at, result);
            if (((int)count >> bit & 1) != 0)
                result = result is Constant
                    ? new VariableValue(at, variable)
                    : new Binary(at, BinaryOperator.Multiply, "^", result, new VariableValue(at, variable));
        }

        return new Sequence(at, [new Assignment(at, variable, new Conversion(at, number, ValueKind.Float))], result);
    }

    private static Sequence Square(CodeLocation at, Expression value)
    {
        var variable = new Variable(null);
        return new Sequence(at, [new Assignment(at, variable, value)],
            new Binary(at, BinaryOperator.Multiply, "^", new VariableValue(at, variable), new VariableValue(at, variable)));
    }

    // The first element of a table is number 1, and of a list of the shared form number 0.
    private Expression Index(ExpressionSyntax key) => ToIndex(Value(key));

    private static Expression ToIndex(Expression position)
    {
        var at = position.Location;
        return position switch
        {
            Constant { Value: { IsInteger: true } value } constant when constant.ValueKind == ValueKind.Integer => Integer(at, value.AsInteger() - 1),
            Constant { Value.IsString: true } => throw new ScriptCompileException("Tables with names as keys are not supported, only lists.", at),
            _ => new Binary(at, BinaryOperator.Subtract, "[]", position, Integer(at, 1))
        };
    }

    private NewList ReadTable(TableConstructorExpressionSyntax table)
    {
        List<Expression> elements = [];
        foreach (var field in table.Fields)
            elements.Add(field is UnkeyedTableFieldSyntax { Value: var value }
                ? Value(value)
                : throw Error(field, "Tables with keys are not supported, only lists such as {1, 2, 3}."));
        return new NewList(At(table), elements) { IsTable = true };
    }

    private Expression ReadMember(MemberAccessExpressionSyntax access)
    {
        var at = At(access);
        return PathOf(access) switch
        {
            "math.maxinteger" => Integer(at, long.MaxValue),
            "math.mininteger" => Integer(at, long.MinValue),
            { } path => throw Error(access, $"'{path}' is not supported here."),
            _ => throw Error(access, "Tables with names as keys are not supported, only lists.")
        };
    }

    /// <returns>For example "math.floor", or <c>null</c> if this is not a name in a library or a group of hooks.</returns>
    private string? PathOf(ExpressionSyntax expression)
        => expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Name: var group }, MemberName.Text: var name } && Find(group) is null
            ? $"{group}.{name}"
            : null;

    private static IReadOnlyList<ExpressionSyntax> Arguments(FunctionArgumentSyntax argument) => argument switch
    {
        ExpressionListFunctionArgumentSyntax list => [.. list.Expressions],
        StringFunctionArgumentSyntax text => [text.Expression],
        TableConstructorFunctionArgumentSyntax table => [table.TableConstructor],
        _ => throw Error(argument, $"{Describe(argument)} is not supported.")
    };

    private Statement ReadCallStatement(ExpressionSyntax expression)
    {
        var at = At(expression);
        if (expression is FunctionCallExpressionSyntax call)
        {
            var arguments = Arguments(call.Argument);
            var name = call.Expression is IdentifierNameSyntax { Name: var simple } && Find(simple) is null ? simple : FindHook(call.Expression) is null ? PathOf(call.Expression) : null;
            switch (name)
            {
                case "print":
                    return new Print(at, Joined(at, arguments));
                case "table.insert":
                    return ReadInsert(call, arguments);
                case "os.exit":
                    return ReadExit(call, arguments);
            }
        }

        if (expression is not (FunctionCallExpressionSyntax or MethodCallExpressionSyntax))
            throw Error(expression, "Only a call can be a statement.");
        return new Evaluate(at, ReadCall((PrefixExpressionSyntax)expression, false)!);
    }

    // As print does it, with a tabulator between the values.
    private Expression Joined(CodeLocation at, IReadOnlyList<ExpressionSyntax> values)
    {
        Expression? result = null;
        foreach (var value in values)
        {
            var text = ToText(value);
            result = result is null
                ? text
                : new Binary(at, BinaryOperator.AddOrJoin, "print", new Binary(at, BinaryOperator.AddOrJoin, "print", result, String(at, "\t")), text);
        }

        return result ?? String(at, "");
    }

    private static Constant String(CodeLocation at, string text) => new(at, VMValue.FromString(text), ValueKind.String);

    private Text ToText(ExpressionSyntax value) => new(At(value), Value(value), s_style, false);

    private Block ReadInsert(FunctionCallExpressionSyntax call, IReadOnlyList<ExpressionSyntax> arguments)
    {
        var at = At(call);
        if (arguments.Count is not (2 or 3))
            throw Error(call, "table.insert takes a list, a position if it is not the end, and a value.");

        List<Statement> result = [];
        var list = Keep(Value(arguments[0]), result);
        if (arguments.Count == 3)
        {
            var index = Index(arguments[1]);
            result.Add(new Evaluate(at, new InsertAt(at, list(), index, Value(arguments[2]))));
        }
        else
        {
            // The value first, because it could change the list.
            var value = Keep(Value(arguments[1]), result);
            result.Add(new Evaluate(at, new SetElement(at, list(), new Length(at, list()), value()) { IsTable = true }));
        }

        return new Block(at, result);
    }

    private Exit ReadExit(FunctionCallExpressionSyntax call, IReadOnlyList<ExpressionSyntax> arguments)
    {
        var at = At(call);
        if (arguments.Count == 0)
            return new Exit(at, 0);
        if (arguments.Count > 1 || Value(arguments[0]) is not Constant { Value.IsInteger: true } code)
            throw Error(call, "os.exit takes one number that is written in the source, true or false.");
        return new Exit(at, code.ValueKind == ValueKind.Boolean ? 1 - code.Value.AsInteger() : code.Value.AsInteger());
    }

    private HookSignature? FindHook(ExpressionSyntax callee) => PathOf(callee) is { } path ? m_hooks.Find(path.Replace(".", "::")) : null;

    /// <param name="call">The call.</param>
    /// <param name="needsResult">Whether its value is used.</param>
    /// <returns><c>null</c> if the call is known to have no result.</returns>
    private Expression? ReadCall(PrefixExpressionSyntax call, bool needsResult = true)
    {
        var at = At(call);
        if (call is MethodCallExpressionSyntax method)
        {
            var text = Value(method.Expression);
            var rest = Arguments(method.Argument);
            return method.Identifier.Text switch
            {
                "sub" => ReadSub(call, text, rest),
                "len" when rest.Count == 0 => new Length(at, text),
                var name => throw Error(call, $"The method '{name}' is not supported. Hooks are called with a dot.")
            };
        }

        var function = (FunctionCallExpressionSyntax)call;
        var arguments = Arguments(function.Argument);
        if (function.Expression is IdentifierNameSyntax { Name: var simple })
        {
            switch (Find(simple))
            {
                case FunctionSymbol symbol:
                    return ReadCall(at, symbol, arguments);
                case not null:
                    throw Error(call, $"'{simple}' is not a function.");
            }

            return simple switch
            {
                "tostring" when arguments.Count == 1 => ToText(arguments[0]),
                "print" => null,
                "ipairs" or "pairs" => throw Error(call, $"{simple} is only supported as 'for i, v in ipairs(list) do'."),
                _ => throw Error(call, $"There is no function or hook '{simple}'.")
            };
        }

        if (FindHook(function.Expression) is { } hook)
        {
            var result = new HookCall(at, hook, [.. arguments.Select(Value)]);
            return needsResult && hook.Result is VMValueKind.Integer ? new RangeCheck(at, result, long.MinValue, long.MaxValue) : result;
        }

        if (PathOf(function.Expression) is not { } path)
            throw Error(call, "Only functions with a name and hooks can be called.");
        return path switch
        {
            "string.sub" when arguments.Count > 0 => ReadSub(call, Value(arguments[0]), [.. arguments.Skip(1)]),
            "string.len" when arguments.Count == 1 => new Length(at, Value(arguments[0])),
            "math.floor" when arguments.Count == 1 => new RangeCheck(at, new Floor(at, Value(arguments[0])), long.MinValue, long.MaxValue),
            "table.remove" when arguments.Count is 1 or 2 => ReadRemove(at, arguments),
            "table.insert" or "os.exit" => null,
            _ => throw Error(call, $"There is no function or hook '{path}'. Hooks are declared with a comment: -- hook {path.Replace(".", "::")}(int) -> int")
        };
    }

    private Cryptex.Compiler.Tree.Call ReadCall(CodeLocation at, FunctionSymbol function, IReadOnlyList<ExpressionSyntax> arguments)
    {
        if (m_function is null)
            m_calls.Add(new CallFromOutside(function, m_position - 1, at));
        else
            m_function.Calls.Add(function);

        List<Expression> values = [.. arguments.Select(Value)];
        while (values.Count < function.Function.Parameters.Count)
            values.Add(new Nil(at));
        return new Cryptex.Compiler.Tree.Call(at, function.Function, values);
    }

    private TextPart ReadSub(SyntaxNode call, Expression text, IReadOnlyList<ExpressionSyntax> positions)
    {
        if (positions.Count is not (1 or 2))
            throw Error(call, "'sub' takes the first position, and the last one if it is not the end.");

        var first = Value(positions[0]);
        return new TextPart(At(call), text, first, positions.Count == 2 ? Value(positions[1]) : Integer(At(call), -1));
    }

    private Sequence ReadRemove(CodeLocation at, IReadOnlyList<ExpressionSyntax> arguments)
    {
        var list = new Variable(null);
        var value = Value(arguments[0]);
        var index = arguments.Count == 2
            ? Index(arguments[1])
            : new Binary(at, BinaryOperator.Subtract, "-", new Length(at, new VariableValue(at, list)), Integer(at, 1));
        return new Sequence(at, [new Assignment(at, list, value)], new RemoveAt(at, new VariableValue(at, list), index) { IsTable = true });
    }
}
