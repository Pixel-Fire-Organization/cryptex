using System.Numerics;
using Cryptex.VM.Execution;
using Cryptex.VM.Hooks;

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

    /// <summary>
    ///     Like <see cref="Add" />, but if one side is a string, it joins the text of both. A number has the text that
    ///     <see cref="Print" /> writes.
    /// </summary>
    AddOrJoin,

    /// <summary>Like <see cref="Add" />, but it also joins two strings. Unlike <see cref="AddOrJoin" />, it takes no string and number.</summary>
    AddOrConcatenate,
    Subtract,
    Multiply,

    /// <summary>The exact result, so only for floats.</summary>
    Divide,

    /// <summary>For integers. Drops the remainder, so -7 by 2 is -3.</summary>
    DivideToWhole,

    /// <summary>The remainder has the sign of the left side.</summary>
    Remainder,

    /// <summary>Always gives a float, also for two integers.</summary>
    DivideToFloat,

    /// <summary>Rounds down, so -7 by 2 is -4. The result is a whole number, but a float if one side is a float.</summary>
    FloorDivide,

    /// <summary>What <see cref="FloorDivide" /> leaves. It has the sign of the right side.</summary>
    FloorRemainder,

    /// <summary>For integers. A negative exponent stops the script.</summary>
    Power,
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

/// <summary>
///     No value: an empty slot. It fits every variable, parameter, result and element, whatever their kind. Calculating
///     with it stops the script.
/// </summary>
public sealed record Nil(CodeLocation Location) : Expression(Location);

public sealed record VariableValue(CodeLocation Location, Variable Variable) : Expression(Location);

/// <param name="Symbol">The operator in the source language, for messages. Also in the other operators.</param>
public sealed record Unary(CodeLocation Location, UnaryOperator Operator, string Symbol, Expression Operand) : Expression(Location);

/// <summary>Evaluates the left side first.</summary>
public sealed record Binary(CodeLocation Location, BinaryOperator Operator, string Symbol, Expression Left, Expression Right)
    : Expression(Location);

/// <summary>Two values are also equal if both are <see cref="Nil" />, and not equal if one is.</summary>
public sealed record Comparison(CodeLocation Location, ComparisonOperator Operator, string Symbol, Expression Left, Expression Right)
    : Expression(Location);

/// <summary>
///     "And" or "or", which skips the right side if the left one decides. A number is false if it is 0. If the value
///     is used and not only tested, both sides must be booleans.
/// </summary>
public sealed record Logical(CodeLocation Location, bool IsAnd, Expression Left, Expression Right) : Expression(Location);

/// <summary>
///     "And" or "or" with one of its sides as value. Only <see cref="Nil" /> and false count as false. The right side is
///     only evaluated if it is the value.
/// </summary>
public sealed record Choice(CodeLocation Location, bool IsAnd, Expression Left, Expression Right) : Expression(Location)
{
    /// <summary>Whether 0, an empty string and an empty list count as false too, as in Python.</summary>
    public bool IsEmptyFalse { get; init; }
}

/// <summary>A condition that is true for everything but <see cref="Nil" /> and false, so also for 0.</summary>
public sealed record IsTruthy(CodeLocation Location, Expression Value) : Expression(Location)
{
    /// <inheritdoc cref="Choice.IsEmptyFalse" />
    public bool IsEmptyFalse { get; init; }
}

public sealed record IsNil(CodeLocation Location, Expression Value) : Expression(Location);

public sealed record Not(CodeLocation Location, Expression Operand) : Expression(Location);

/// <summary>Its value is the one that was assigned. The first assignment decides the kind of the variable.</summary>
public sealed record Assignment(CodeLocation Location, Variable Variable, Expression Value) : Expression(Location);

/// <summary>Adds 1 to a variable, or subtracts it.</summary>
/// <param name="IsPrefix">Whether the value is the one after the change.</param>
public sealed record Step(CodeLocation Location, Variable Variable, bool IsIncrement, bool IsPrefix, string Symbol) : Expression(Location);

/// <summary>The first value if the condition is true, otherwise the second one. Only that one is evaluated.</summary>
public sealed record Conditional(CodeLocation Location, Expression Condition, Expression WhenTrue, Expression WhenFalse)
    : Expression(Location);

/// <summary>Converts an integer to a float, or a float to an integer without its fraction.</summary>
/// <param name="Target">The other one of the two kinds.</param>
public sealed record Conversion(CodeLocation Location, Expression Value, ValueKind Target) : Expression(Location);

/// <summary>The highest integer that is not above a number.</summary>
public sealed record Floor(CodeLocation Location, Expression Value) : Expression(Location);

/// <summary>
///     Shifts the 64 bits of an integer to the left, or to the right if the count is negative, and fills with zeros. The
///     result has a sign again.
/// </summary>
public sealed record Shift64(CodeLocation Location, Expression Value, Expression Count) : Expression(Location);

/// <summary>The text of a value, as a language writes it.</summary>
/// <param name="IsForJoining">Whether only numbers and strings are allowed. <see cref="Nil" /> stops the script then.</param>
public sealed record Text(CodeLocation Location, Expression Value, TextStyle Style, bool IsForJoining) : Expression(Location);

/// <summary>A part of a string. Both positions start at 1, are included, and count from the end if they are negative.</summary>
public sealed record TextPart(CodeLocation Location, Expression Value, Expression First, Expression Last) : Expression(Location);

/// <summary>
///     A new string or list with a part of another one. The first index is 0, and the last one is not included. An index
///     counts from the end if it is negative, and one that is outside means the start or the end.
/// </summary>
/// <param name="First">If it is <see cref="Nil" />, the part begins at the start.</param>
/// <param name="Last">If it is <see cref="Nil" />, the part goes to the end.</param>
public sealed record Slice(CodeLocation Location, Expression Value, Expression First, Expression Last) : Expression(Location);

/// <summary>
///     Keeps the lowest bits of an integer, as an integer type with a sign and a fixed size does. A float stays as it is.
/// </summary>
public sealed record Wrap(CodeLocation Location, Expression Value, int Bits) : Expression(Location);

/// <summary>Stops the script if an integer is outside these limits.</summary>
public sealed record RangeCheck(CodeLocation Location, Expression Value, BigInteger Lowest, BigInteger Highest) : Expression(Location);

/// <summary>Evaluates several expressions and has the value of the last one.</summary>
public sealed record Sequence(CodeLocation Location, IReadOnlyList<Expression> Effects, Expression Value) : Expression(Location);

/// <summary>Runs statements, and then has a value. The statements may not leave the function or a loop around it.</summary>
public sealed record Compound(CodeLocation Location, IReadOnlyList<Statement> Statements, Expression Value) : Expression(Location);

/// <summary>Calls a function. The arguments are evaluated from left to right.</summary>
public sealed record Call(CodeLocation Location, Function Function, IReadOnlyList<Expression> Arguments) : Expression(Location);

/// <summary>Calls a function of the application.</summary>
/// <param name="Hook">One of <see cref="Program.Hooks" />.</param>
public sealed record HookCall(CodeLocation Location, HookSignature Hook, IReadOnlyList<Expression> Arguments) : Expression(Location);

/// <summary>
///     A new list with these elements. A list can grow, and all variables that hold it share its elements, as with
///     <c>List</c> in C#. All elements have one kind.
/// </summary>
public sealed record NewList(CodeLocation Location, IReadOnlyList<Expression> Elements) : Expression(Location)
{
    /// <summary>The kind of the elements, if the language declares it.</summary>
    public ValueKind? ElementKind { get; init; }

    /// <summary>Whether it is a table of Lua: it ends with the last element that is not <see cref="Nil" />.</summary>
    public bool IsTable { get; init; }
}

/// <summary>A new list that contains one value several times. A negative count stops the script.</summary>
public sealed record FilledList(CodeLocation Location, Expression Count, Expression Value) : Expression(Location);

/// <summary>The element of a list, or one character of a string. The first index is 0. A wrong index stops the script.</summary>
public sealed record Element(CodeLocation Location, Expression List, Expression Index) : Expression(Location)
{
    /// <summary>Whether the list is a table of Lua, where a wrong index gives <see cref="Nil" />.</summary>
    public bool IsTable { get; init; }
}

/// <summary>Replaces an element of a list. Its value is the new element. A wrong index stops the script.</summary>
public sealed record SetElement(CodeLocation Location, Expression List, Expression Index, Expression Value) : Expression(Location)
{
    /// <summary>
    ///     Whether the list is a table of Lua. The index after the last element adds one there, and <see cref="Nil" /> in
    ///     the last element removes it.
    /// </summary>
    public bool IsTable { get; init; }
}

/// <summary>The number of elements of a list or characters of a string.</summary>
public sealed record Length(CodeLocation Location, Expression List) : Expression(Location);

/// <summary>Adds an element at the end of a list. Its value is the new length.</summary>
public sealed record Append(CodeLocation Location, Expression List, Expression Value) : Expression(Location);

/// <summary>Takes the last element from a list. An empty list stops the script.</summary>
public sealed record RemoveLast(CodeLocation Location, Expression List) : Expression(Location);

/// <summary>Takes an element from a list, and moves those after it. A wrong index stops the script.</summary>
public sealed record RemoveAt(CodeLocation Location, Expression List, Expression Index) : Expression(Location)
{
    /// <summary>Whether the list is a table of Lua. The index after the last element gives <see cref="Nil" /> there.</summary>
    public bool IsTable { get; init; }
}

/// <summary>
///     Puts an element in front of the one at an index, or at the end. Its value is the element. A wrong index stops the
///     script.
/// </summary>
public sealed record InsertAt(CodeLocation Location, Expression List, Expression Index, Expression Value) : Expression(Location);

/// <summary>The code of one character of a string. A wrong index stops the script.</summary>
public sealed record CharacterCode(CodeLocation Location, Expression Text, Expression Index) : Expression(Location);
