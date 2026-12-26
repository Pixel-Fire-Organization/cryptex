using System.Runtime.CompilerServices;
using Cryptex.Compiler.Tree;
using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Compiler;

/// <summary>What <see cref="KindResolver" /> and <see cref="CodeGenerator" /> both have to know.</summary>
internal static class Operators
{
    /// <returns><c>null</c> if the operator does not take values of this kind.</returns>
    internal static OpCodes? FindOpCode(BinaryOperator op, ValueKind kind)
    {
        if (kind == ValueKind.Integer)
            return op switch
            {
                BinaryOperator.Add or BinaryOperator.AddOrJoin or BinaryOperator.AddOrConcatenate => OpCodes.Add,
                BinaryOperator.Subtract => OpCodes.Sub,
                BinaryOperator.Multiply => OpCodes.Mul,
                BinaryOperator.DivideToWhole => OpCodes.Div,
                BinaryOperator.Remainder => OpCodes.Mod,
                BinaryOperator.Power => OpCodes.Pow,
                BinaryOperator.And => OpCodes.And,
                BinaryOperator.Or => OpCodes.Or,
                BinaryOperator.Xor => OpCodes.Xor,
                BinaryOperator.ShiftLeft => OpCodes.ShlMem,
                BinaryOperator.ShiftRight => OpCodes.ShrMem,
                _ => null
            };

        if (kind == ValueKind.Float)
            return op switch
            {
                BinaryOperator.Add or BinaryOperator.AddOrJoin or BinaryOperator.AddOrConcatenate => OpCodes.AddF,
                BinaryOperator.Subtract => OpCodes.SubF,
                BinaryOperator.Multiply => OpCodes.MulF,
                BinaryOperator.Divide => OpCodes.DivF,
                _ => null
            };

        return null;
    }

    internal static bool IsIntegerConstant(Expression expression)
        => expression is Constant constant && constant.ValueKind == ValueKind.Integer;

    // Parsers may read long chains such as "1 + 1 + ..." without recursion, but walking them needs the stack, and
    // running out of it would end the host process.
    internal static void EnsureStack(Node node)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw new ScriptCompileException("The code is nested too deeply.", node.Location);
    }
}
