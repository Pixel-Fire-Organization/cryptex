using System.Numerics;
using Cryptex.Exceptions;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions;

/// <summary>Lengths and positions, which come from a constant or from a slot.</summary>
internal static class IntegerOperand
{
    /// <summary>Whether the operand is of a type that <see cref="GetValue" /> can read.</summary>
    internal static bool IsAllowed(ScriptInstructionArgument operand)
        => operand.Type is InstructionArgumentType.MemoryAddress or InstructionArgumentType.Constant;

    /// <returns>False if the position is below 0, or not below <paramref name="end" />.</returns>
    internal static bool TryGetPosition(Executor vm, ScriptInstructionArgument operand, int end, out int position)
    {
        var value = GetValue(vm, operand);
        var inside = value.TryGetSmallInteger(out var number) && number >= 0 && number < end;
        position = inside ? (int)number : 0;
        return inside;
    }

    /// <summary>Gets the length of something new. More than .NET can hold counts as too much memory.</summary>
    internal static int GetLength(Executor vm, ScriptInstructionArgument operand, int maximum)
    {
        BigInteger length = GetValue(vm, operand).AsInteger();
        if (length.Sign < 0)
            throw new VMRuntimeException(ErrorCodes.VM2012_InstructionArgumentIsOutOfRange);
        if (length > maximum)
            throw new VMRuntimeException(ErrorCodes.VM2024_MemoryLimitExceeded);

        return (int)length;
    }

    private static VMValue GetValue(Executor vm, ScriptInstructionArgument operand)
    {
        var value = operand.Type is InstructionArgumentType.Constant
            ? vm.GetConstant(operand.Value)
            : vm.GetMemory().GetSlot(operand.Value);
        return value.IsInteger ? value : throw new VMRuntimeException(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation);
    }
}
