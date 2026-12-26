using System.Numerics;
using Cryptex.Compiler;
using Cryptex.Compiler.Tree;
using Cryptex.VM.Execution;

namespace CSharpTranspiler.Compilation;

/// <summary>The operators of C# for the supported types, with its rules for mixed types, overflow and constants.</summary>
internal static class Operators
{
    /// <exception cref="ScriptCompileException">C# has no such operator, or it fails for constants.</exception>
    internal static Value Calculate(CodeLocation location, BinaryOperator op, string symbol, Value left, Value right)
    {
        if (op is BinaryOperator.AddOrJoin && (left.Type == CSharpType.String || right.Type == CSharpType.String))
            return Join(location, symbol, left, right);
        if (op is BinaryOperator.ShiftLeft or BinaryOperator.ShiftRight)
            return Shift(location, op, symbol, left, right);
        if (left.Type == CSharpType.Bool && right.Type == CSharpType.Bool && op is BinaryOperator.And or BinaryOperator.Or or BinaryOperator.Xor)
            return CombineBooleans(location, op, symbol, left, right);
        if (FindCommonType(left, right) is not { } type)
            throw NotSupported(location, symbol, left, right);

        left = Conversions.Convert(left, type);
        right = Conversions.Convert(right, type);
        if (type == CSharpType.Decimal)
            return CalculateDecimal(location, op, symbol, left, right);

        if (op is BinaryOperator.Divide)
            op = BinaryOperator.DivideToWhole;
        if (left.Constant is { } leftConstant && right.Constant is { } rightConstant)
            return op is BinaryOperator.DivideToWhole or BinaryOperator.Remainder && rightConstant.AsInteger().IsZero
                ? throw new ScriptCompileException("Division by the constant 0.", location)
                : Fit(location, Calculate(op, leftConstant.AsInteger(), rightConstant.AsInteger()), type);

        Expression node = new Binary(location, op, symbol, left.Node, right.Node);
        if (type is NumberType number)
            node = op switch
            {
                BinaryOperator.AddOrJoin or BinaryOperator.Subtract or BinaryOperator.Multiply => new Wrap(location, node, number.Bits),
                // Only the lowest number divided by -1 is too large. C# throws an exception then.
                BinaryOperator.DivideToWhole when right.Constant is null || right.Constant.Value.AsInteger() == BigInteger.MinusOne
                    => new RangeCheck(location, node, number.Lowest, number.Highest),
                _ => node
            };
        return new Value(node, type);
    }

    private static BigInteger Calculate(BinaryOperator op, BigInteger left, BigInteger right) => op switch
    {
        BinaryOperator.AddOrJoin => left + right,
        BinaryOperator.Subtract => left - right,
        BinaryOperator.Multiply => left * right,
        BinaryOperator.DivideToWhole => left / right,
        BinaryOperator.Remainder => left % right,
        BinaryOperator.And => left & right,
        BinaryOperator.Or => left | right,
        _ => left ^ right
    };

    private static Value CalculateDecimal(CodeLocation location, BinaryOperator op, string symbol, Value left, Value right)
    {
        if (op is not (BinaryOperator.AddOrJoin or BinaryOperator.Subtract or BinaryOperator.Multiply or BinaryOperator.Divide))
            throw NotSupported(location, symbol, left, right);
        if (left.Constant is not { } leftConstant || right.Constant is not { } rightConstant)
            return new Value(new Binary(location, op, symbol, left.Node, right.Node), CSharpType.Decimal);

        var (a, b) = (leftConstant.AsFloat(), rightConstant.AsFloat());
        if (op is BinaryOperator.Divide && b == 0m)
            throw new ScriptCompileException("Division by the constant 0.", location);
        try
        {
            return Value.Of(location, VMValue.FromFloat(op switch
            {
                BinaryOperator.AddOrJoin => a + b,
                BinaryOperator.Subtract => a - b,
                BinaryOperator.Multiply => a * b,
                _ => a / b
            }), CSharpType.Decimal);
        }
        catch (OverflowException)
        {
            throw new ScriptCompileException("The result is outside the range of 'decimal'.", location);
        }
    }

    private static Value Shift(CodeLocation location, BinaryOperator op, string symbol, Value left, Value right)
    {
        if (left.Type == CSharpType.Char)
            left = Conversions.Convert(left, CSharpType.Int);
        if (Conversions.TryConvert(right, CSharpType.Int) is not { } count || (left.Type != CSharpType.Int && left.Type != CSharpType.Long && left.Type != CSharpType.BigInteger))
            throw NotSupported(location, symbol, left, right);

        if (left.Type is not NumberType number)
            return ShiftUnbounded(location, op, symbol, left, count);

        // C# only looks at the lowest bits of the count.
        var highest = number.Bits - 1;
        if (count.Constant is { } constant)
            count = Value.Of(count.Location, constant.AsInteger() & highest, CSharpType.Int);
        else
            count = new Value(new Binary(location, BinaryOperator.And, symbol, count.Node, Value.Of(location, highest, CSharpType.Int).Node), CSharpType.Int);

        if (left.Constant is { } value && count.Constant is { } amount)
        {
            var shifted = op is BinaryOperator.ShiftLeft
                ? value.AsInteger() << (int)amount.AsInteger()
                : value.AsInteger() >> (int)amount.AsInteger();
            var half = BigInteger.One << highest;
            return Value.Of(location, ((shifted + half) & ((half << 1) - 1)) - half, number);
        }

        Expression node = new Binary(location, op, symbol, left.Node, count.Node);
        return new Value(op is BinaryOperator.ShiftLeft ? new Wrap(location, node, number.Bits) : node, number);
    }

    // A negative count shifts to the other side.
    private static Value ShiftUnbounded(CodeLocation location, BinaryOperator op, string symbol, Value left, Value count)
    {
        var opposite = op is BinaryOperator.ShiftLeft ? BinaryOperator.ShiftRight : BinaryOperator.ShiftLeft;
        if (count.Constant is { } constant)
        {
            var amount = constant.AsInteger();
            return new Value(new Binary(location, amount.Sign < 0 ? opposite : op, symbol, left.Node,
                Value.Of(location, BigInteger.Abs(amount), CSharpType.BigInteger).Node), left.Type);
        }

        var value = new Variable(null, ValueKind.Integer);
        var hiddenCount = new Variable(null, ValueKind.Integer);
        return new Value(new Sequence(location, [new Assignment(location, value, left.Node), new Assignment(location, hiddenCount, count.Node)],
            new Conditional(location, new Comparison(location, ComparisonOperator.Less, symbol, Read(hiddenCount), Value.Of(location, 0, CSharpType.Int).Node),
                new Binary(location, opposite, symbol, Read(value), new Unary(location, UnaryOperator.Negate, symbol, Read(hiddenCount))),
                new Binary(location, op, symbol, Read(value), Read(hiddenCount)))), left.Type);

        VariableValue Read(Variable variable) => new(location, variable);
    }

    // Both sides are evaluated, unlike with "&&" and "||".
    private static Value CombineBooleans(CodeLocation location, BinaryOperator op, string symbol, Value left, Value right)
    {
        if (op is BinaryOperator.Xor)
            return Compare(location, ComparisonOperator.NotEqual, symbol, left, right);
        if (left.IsConstant && right.IsConstant)
            return Combine(location, op is BinaryOperator.And, left, right);

        var first = new Variable(null, ValueKind.Boolean);
        var second = new Variable(null, ValueKind.Boolean);
        return new Value(new Sequence(location,
            [new Assignment(location, first, left.Node), new Assignment(location, second, right.Node)],
            new Logical(location, op is BinaryOperator.And, new VariableValue(location, first), new VariableValue(location, second))), CSharpType.Bool);
    }

    /// <summary>"&amp;&amp;" or "||".</summary>
    internal static Value Combine(CodeLocation location, bool isAnd, Value left, Value right)
    {
        var symbol = isAnd ? "&&" : "||";
        if (left.Type != CSharpType.Bool || right.Type != CSharpType.Bool)
            throw NotSupported(location, symbol, left, right);
        if (left.Constant is { } a && right.Constant is { } b)
            return Value.Of(location, isAnd ? IsTrue(a) && IsTrue(b) : IsTrue(a) || IsTrue(b));

        return new Value(new Logical(location, isAnd, left.Node, right.Node), CSharpType.Bool);
    }

    internal static Value Compare(CodeLocation location, ComparisonOperator op, string symbol, Value left, Value right)
    {
        var isEquality = op is ComparisonOperator.Equal or ComparisonOperator.NotEqual;
        var type = left.Type == right.Type && (left.Type == CSharpType.Char || (isEquality && (left.Type == CSharpType.Bool || left.Type == CSharpType.String)))
            ? left.Type
            : FindCommonType(left, right) ?? throw NotSupported(location, symbol, left, right);

        left = Conversions.Convert(left, type);
        right = Conversions.Convert(right, type);
        if (left.Constant is not { } a || right.Constant is not { } b)
            return new Value(new Comparison(location, op, symbol, left.Node, right.Node), CSharpType.Bool);

        var order = type.Kind == ValueKind.String ? string.CompareOrdinal(a.AsString(), b.AsString())
            : type.Kind == ValueKind.Float ? a.AsFloat().CompareTo(b.AsFloat())
            : a.AsInteger().CompareTo(b.AsInteger());
        return Value.Of(location, op switch
        {
            ComparisonOperator.Equal => order == 0,
            ComparisonOperator.NotEqual => order != 0,
            ComparisonOperator.Less => order < 0,
            ComparisonOperator.LessOrEqual => order <= 0,
            ComparisonOperator.Greater => order > 0,
            _ => order >= 0
        });
    }

    /// <param name="location">Where the operator is.</param>
    /// <param name="operand">The value.</param>
    /// <param name="isLiteral">Whether the number is directly behind the sign.</param>
    internal static Value Negate(CodeLocation location, Value operand, bool isLiteral)
    {
        // The lowest numbers have no literal of their own: C# reads the number behind the sign as a larger type.
        if (operand.Type is NumberType && operand.Constant is { } literal)
        {
            var value = -literal.AsInteger();
            if (operand.Type == CSharpType.UInt)
                return Value.Of(location, value, value == int.MinValue && isLiteral ? CSharpType.Int : CSharpType.Long);
            if (operand.Type == CSharpType.ULong && value == long.MinValue && isLiteral)
                return Value.Of(location, value, CSharpType.Long);
        }

        operand = Promote(location, "-", operand);
        if (operand.Constant is { } constant)
            return operand.Type is NumberType
                ? Fit(location, -constant.AsInteger(), operand.Type)
                : Value.Of(location, VMValue.FromFloat(-constant.AsFloat()), operand.Type);

        Expression node = new Unary(location, UnaryOperator.Negate, "-", operand.Node);
        return new Value(operand.Type is NumberType number ? new Wrap(location, node, number.Bits) : node, operand.Type);
    }

    internal static Value Complement(CodeLocation location, Value operand)
    {
        operand = Promote(location, "~", operand);
        if (!operand.Type.IsWhole)
            throw NotSupported(location, "~", operand);

        return operand.Constant is { } constant
            ? Value.Of(location, ~constant.AsInteger(), operand.Type)
            : new Value(new Unary(location, UnaryOperator.BitwiseNot, "~", operand.Node), operand.Type);
    }

    /// <summary>Makes an "int" from a character, as every operator with one operand does.</summary>
    internal static Value Promote(CodeLocation location, string symbol, Value operand)
    {
        if (operand.Type == CSharpType.Char)
            operand = Conversions.Convert(operand, CSharpType.Int);
        if (operand.Type == CSharpType.UInt || operand.Type == CSharpType.ULong)
            throw NoUnsigned(operand);
        return operand.Type.IsWhole || operand.Type == CSharpType.Decimal ? operand : throw NotSupported(location, symbol, operand);
    }

    internal static Value Not(CodeLocation location, Value operand)
    {
        if (operand.Type != CSharpType.Bool)
            throw NotSupported(location, "!", operand);

        return operand.Constant is { } constant
            ? Value.Of(location, !IsTrue(constant))
            : new Value(new Not(location, operand.Node), CSharpType.Bool);
    }

    internal static bool IsTrue(VMValue value) => !value.AsInteger().IsZero;

    /// <summary>Joins the texts of two values. A number has the text that printing it writes.</summary>
    internal static Value Join(CodeLocation location, string symbol, Value left, Value right)
    {
        left = ToText(left);
        right = ToText(right);
        return left.Constant is { } a && right.Constant is { } b && left.Type == CSharpType.String && right.Type == CSharpType.String
            ? Value.Of(location, a.AsString() + b.AsString())
            : new Value(new Binary(location, BinaryOperator.AddOrJoin, symbol, left.Node, right.Node), CSharpType.String);
    }

    /// <returns>A value that can be printed or joined with a text.</returns>
    internal static Value ToText(Value value)
    {
        if (value.Type is ListType || value.Type == CSharpType.Void)
            throw new ScriptCompileException($"'{value.Type}' has no text; use its elements.", value.Location);
        if (value.Type != CSharpType.Bool)
            return value;

        return new Value(new Conditional(value.Location, value.Node, Value.Of(value.Location, bool.TrueString).Node,
            Value.Of(value.Location, bool.FalseString).Node), CSharpType.String);
    }

    /// <returns>The type in which C# calculates with both, or <c>null</c> if there is none.</returns>
    private static CSharpType? FindCommonType(Value left, Value right)
    {
        var (a, b) = (left.Type, right.Type);
        if (!IsNumber(a) || !IsNumber(b))
            return null;
        if (a == CSharpType.Decimal || b == CSharpType.Decimal)
            return a == CSharpType.BigInteger || b == CSharpType.BigInteger ? null : CSharpType.Decimal;
        if (a == CSharpType.BigInteger || b == CSharpType.BigInteger)
            return CSharpType.BigInteger;
        if (a == CSharpType.ULong || b == CSharpType.ULong)
            throw NoUnsigned(a == CSharpType.ULong ? left : right);
        if (a == CSharpType.Long || b == CSharpType.Long)
            return CSharpType.Long;
        if (a != CSharpType.UInt && b != CSharpType.UInt)
            return CSharpType.Int;

        // C# calculates with "uint" if the other side fits into it.
        var (unsigned, other) = a == CSharpType.UInt ? (left, right) : (right, left);
        return other.IsConstant || other.Type == CSharpType.Char ? throw NoUnsigned(unsigned) : CSharpType.Long;
    }

    private static bool IsNumber(CSharpType type) => type.IsWhole || type == CSharpType.Decimal || type == CSharpType.Char;

    private static Value Fit(CodeLocation location, BigInteger value, CSharpType type)
        => type is NumberType number && !number.Contains(value)
            ? throw new ScriptCompileException($"The result {value} is outside the range of '{type}'.", location)
            : Value.Of(location, value, type);

    private static ScriptCompileException NoUnsigned(Value value)
    {
        var hint = value.Constant is { } constant
            ? $" Write {constant.AsInteger()}{(value.Type == CSharpType.UInt ? "L" : " as a BigInteger")}."
            : "";
        return new ScriptCompileException($"The type '{value.Type}' is not supported.{hint}", value.Location);
    }

    private static ScriptCompileException NotSupported(CodeLocation location, string symbol, Value left, Value right)
        => new($"'{symbol}' is not supported between '{left.Type}' and '{right.Type}'.", location);

    internal static ScriptCompileException NotSupported(CodeLocation location, string symbol, Value operand)
        => new($"'{symbol}' is not supported for '{operand.Type}'.", location);
}
