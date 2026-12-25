using Cryptex.VM.Execution;

namespace Cryptex.Compiler.Tree;

public enum UnaryOperator
{
    Plus,
    Negate,
    BitwiseNot
}

public enum BinaryOperator
{
    Add,
    Subtract,
    Multiply,

    /// <summary>The exact result, so only for floats.</summary>
    Divide,

    /// <summary>The remainder has the sign of the left side.</summary>
    Remainder,
    And,
    Or,
    Xor,
    ShiftLeft,
    ShiftRight
}

public enum ComparisonOperator
{
    Equal,
    NotEqual,
    Less,
    LessOrEqual,
    Greater,
    GreaterOrEqual
}

/// <summary>A value that is known when compiling. An integer becomes a float where a float is needed.</summary>
public sealed record Constant(CodeLocation Location, VMValue Value, ValueKind ValueKind) : Expression(Location);

public sealed record VariableValue(CodeLocation Location, Variable Variable) : Expression(Location);

/// <param name="Symbol">The operator in the source language, for messages. Also in the other operators.</param>
public sealed record Unary(CodeLocation Location, UnaryOperator Operator, string Symbol, Expression Operand) : Expression(Location);

/// <summary>Evaluates the left side first.</summary>
public sealed record Binary(CodeLocation Location, BinaryOperator Operator, string Symbol, Expression Left, Expression Right)
    : Expression(Location);

public sealed record Comparison(CodeLocation Location, ComparisonOperator Operator, string Symbol, Expression Left, Expression Right)
    : Expression(Location);

/// <summary>
///     "And" or "or", which skips the right side if the left one decides. A number is false if it is 0. If the value
///     is used and not only tested, both sides must be booleans.
/// </summary>
public sealed record Logical(CodeLocation Location, bool IsAnd, Expression Left, Expression Right) : Expression(Location);

public sealed record Not(CodeLocation Location, Expression Operand) : Expression(Location);

/// <summary>Its value is the one that was assigned. The first assignment decides the kind of the variable.</summary>
public sealed record Assignment(CodeLocation Location, Variable Variable, Expression Value) : Expression(Location);

/// <summary>Adds 1 to a variable, or subtracts it.</summary>
/// <param name="IsPrefix">Whether the value is the one after the change.</param>
public sealed record Step(CodeLocation Location, Variable Variable, bool IsIncrement, bool IsPrefix, string Symbol) : Expression(Location);
