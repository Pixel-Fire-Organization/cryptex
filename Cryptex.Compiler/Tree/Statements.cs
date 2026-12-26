using System.Numerics;
using Cryptex.VM.Execution;

namespace Cryptex.Compiler.Tree;

/// <summary>Evaluates an expression for its effects.</summary>
public sealed record Evaluate(CodeLocation Location, Expression Expression) : Statement(Location);

/// <summary>Several statements in place of one. It is no scope, because front ends resolve all names.</summary>
public sealed record Block(CodeLocation Location, IReadOnlyList<Statement> Statements) : Statement(Location);

public sealed record If(CodeLocation Location, Expression Condition, Statement Then, Statement? Otherwise) : Statement(Location);

/// <param name="Condition">Without one the loop only ends with <see cref="Break" />.</param>
/// <param name="Update">Runs after each round, also after <see cref="Continue" />.</param>
/// <param name="ChecksFirst">Whether the condition is tested before the first round, or only after it.</param>
public sealed record Loop(CodeLocation Location, Expression? Condition, Statement Body, Statement? Update = null, bool ChecksFirst = true)
    : Statement(Location);

/// <summary>Runs the body for each element of a list, also for those that the body adds.</summary>
/// <param name="Item">Gets the element.</param>
public sealed record ForEach(CodeLocation Location, Variable Item, Expression List, Statement Body) : Statement(Location);

/// <summary>Leaves the innermost loop.</summary>
public sealed record Break(CodeLocation Location) : Statement(Location);

/// <summary>Goes to the next round of the innermost loop.</summary>
public sealed record Continue(CodeLocation Location) : Statement(Location);

/// <summary>Prints an integer, float or string.</summary>
public sealed record Print(CodeLocation Location, Expression Value) : Statement(Location);

/// <summary>Ends the function.</summary>
/// <param name="Value">The result. Either all returns of a function have one, or none.</param>
public sealed record Return(CodeLocation Location, Expression? Value) : Statement(Location);

/// <summary>Stops the script with an error.</summary>
public sealed record Fail(CodeLocation Location, ErrorCodes Error) : Statement(Location);

/// <summary>Ends the script.</summary>
public sealed record Exit(CodeLocation Location, BigInteger Code) : Statement(Location);
