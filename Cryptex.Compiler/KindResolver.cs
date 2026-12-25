using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Cryptex.Compiler.Tree;

namespace Cryptex.Compiler;

/// <summary>
///     Works out the kind of every variable and expression, and refuses a program where that is not possible. A
///     variable may be read further up than it gets its first value, so the program is walked until nothing new is
///     found. Only the last walk reports errors.
/// </summary>
internal sealed class KindResolver
{
    private bool m_hasChanged;
    private bool m_isLastWalk;

    /// <exception cref="ScriptCompileException">A kind is unknown, or an operator does not take it.</exception>
    internal static void Resolve(Program program)
    {
        var resolver = new KindResolver();
        do
        {
            resolver.m_hasChanged = false;
            resolver.Walk(program);
        } while (resolver.m_hasChanged);

        resolver.m_isLastWalk = true;
        resolver.Walk(program);
    }

    private void Walk(Program program)
    {
        foreach (var function in program.Functions)
            Walk(function.Body);
    }

    private void Walk(IReadOnlyList<Statement> statements)
    {
        foreach (var statement in statements)
            Walk(statement);
    }

    private void Walk(Statement? statement)
    {
        if (statement is null)
            return;

        Operators.EnsureStack(statement);
        switch (statement)
        {
            case Evaluate evaluate:
                Resolve(evaluate.Expression);
                break;
            case Block block:
                Walk(block.Statements);
                break;
            case If branch:
                ResolveCondition(branch.Condition, false);
                Walk(branch.Then);
                Walk(branch.Otherwise);
                break;
            case Loop loop:
                // In the order of the source, so that the first error is reported.
                if (loop is { Condition: not null, ChecksFirst: true })
                    ResolveCondition(loop.Condition, false);
                Walk(loop.Body);
                Walk(loop.Update);
                if (loop is { Condition: not null, ChecksFirst: false })
                    ResolveCondition(loop.Condition, false);
                break;
            case Print print:
                if (Resolve(print.Value) == ValueKind.Boolean)
                    Report(print, "Printing a boolean is not supported; the VM would print 1 or 0.");
                break;
        }
    }

    // Never null in the last walk, because everything unknown is an error there.
    private ValueKind? Resolve(Expression expression)
    {
        Operators.EnsureStack(expression);
        return expression.Kind = expression switch
        {
            Constant constant => constant.ValueKind,
            VariableValue value => value.Variable.Kind
                                   ?? Report(value, $"The kind of '{value.Variable.Name}' is not known, because it never gets a value of a known kind."),
            Unary unary => ResolveUnary(unary),
            Binary binary => ResolveBinary(binary),
            Assignment assignment => ResolveAssignment(assignment),
            Step step => ResolveStep(step),
            Comparison or Not => ResolveCondition(expression, false),
            Logical => ResolveCondition(expression, true),
            _ => throw new ArgumentException($"{expression.GetType().Name} is unknown.")
        };
    }

    private ValueKind? ResolveUnary(Unary unary)
    {
        if (Resolve(unary.Operand) is not { } kind)
            return null;

        var isSupported = unary.Operator is UnaryOperator.BitwiseNot ? kind == ValueKind.Integer : kind.IsNumber;
        return isSupported
            ? kind
            : Report(unary, $"'{unary.Symbol}' is not supported for {kind}.");
    }

    private ValueKind? ResolveBinary(Binary binary)
    {
        if (!TryResolveSides(binary, binary.Left, binary.Right, out var left, out var right))
            return null;
        if (left == right && Operators.FindOpCode(binary.Operator, left) is not null)
            return left;

        return binary.Operator is BinaryOperator.Divide && left == ValueKind.Integer && right == ValueKind.Integer
            ? Report(binary, "Integer division is not supported because it would drop the remainder; write a float such as 10.0.")
            : Report(binary, $"'{binary.Symbol}' is not supported between {left} and {right}.");
    }

    private ValueKind? ResolveAssignment(Assignment assignment)
    {
        if (Resolve(assignment.Value) is not { } kind)
            return assignment.Variable.Kind;

        if (assignment.Variable.Kind is not { } expected)
        {
            assignment.Variable.Kind = kind;
            m_hasChanged = true;
            return kind;
        }

        return Convert(assignment, assignment.Value, kind, expected) == expected
            ? expected
            : Report(assignment, $"A {expected} variable cannot take a {kind}.");
    }

    private ValueKind? ResolveStep(Step step)
    {
        if (step.Variable.Kind is not { } kind)
            return Report(step, $"The kind of '{step.Variable.Name}' is not known, because it never gets a value of a known kind.");

        return kind.IsNumber ? kind : Report(step, $"'{step.Symbol}' needs a number.");
    }

    /// <param name="condition">What is tested.</param>
    /// <param name="needsBoolean">Whether the value is used, so that a number cannot stand for true or false.</param>
    private ValueKind ResolveCondition(Expression condition, bool needsBoolean)
    {
        Operators.EnsureStack(condition);
        condition.Kind = ValueKind.Boolean;
        switch (condition)
        {
            case Logical logical:
                ResolveCondition(logical.Left, needsBoolean);
                ResolveCondition(logical.Right, needsBoolean);
                break;
            case Not not:
                ResolveCondition(not.Operand, false);
                break;
            case Comparison comparison:
                if (TryResolveSides(comparison, comparison.Left, comparison.Right, out var left, out var right)
                    && !(left == right && CanCompare(comparison.Operator, left)))
                    Report(comparison, $"'{comparison.Symbol}' is not supported between {left} and {right}.");
                break;
            default:
                if (Resolve(condition) is { } kind && (kind == ValueKind.String || (needsBoolean && kind != ValueKind.Boolean)))
                    Report(condition, $"A {kind} cannot be used as a condition here.");
                break;
        }

        return ValueKind.Boolean;
    }

    private static bool CanCompare(ComparisonOperator op, ValueKind kind)
        => kind.IsNumber || (kind == ValueKind.Boolean && op is ComparisonOperator.Equal or ComparisonOperator.NotEqual);

    private bool TryResolveSides(Node node, Expression left, Expression right, [NotNullWhen(true)] out ValueKind? leftKind,
        [NotNullWhen(true)] out ValueKind? rightKind)
    {
        leftKind = Resolve(left);
        rightKind = Resolve(right);
        if (leftKind is null || rightKind is null)
            return false;

        leftKind = Convert(node, left, leftKind, rightKind);
        rightKind = Convert(node, right, rightKind, leftKind);
        return true;
    }

    /// <returns>The kind that the expression has where <paramref name="wanted" /> is needed.</returns>
    private ValueKind Convert(Node node, Expression expression, ValueKind kind, ValueKind wanted)
    {
        if (wanted != ValueKind.Float || !Operators.IsIntegerConstant(expression))
            return kind;

        var integer = ((Constant)expression).Value.AsInteger();
        if (BigInteger.Abs(integer) > (BigInteger)decimal.MaxValue)
            Report(node, $"The number {integer} is out of range for a decimal.");
        return ValueKind.Float;
    }

    private ValueKind? Report(Node node, string message)
        => m_isLastWalk ? throw new ScriptCompileException(message, node.Location) : null;
}
