using System.Numerics;
using Cryptex.Exceptions;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.ArrayInstructions;

/// <summary>Lengths and indexes, which come from a constant or from a slot.</summary>
internal static class ArrayOperands
{
    internal static BigInteger GetInteger(Executor vm, ScriptInstructionArgument operand) => GetValue(vm, operand).AsInteger();

    internal static int GetIndex(Executor vm, ScriptInstructionArgument operand, VMArray array)
    {
        var value = GetValue(vm, operand);
        if (value.TryGetSmallInteger(out var index) && index >= 0 && index < array.Items.Length)
            return (int)index;

        throw new VMRuntimeException(value.IsInteger
            ? ErrorCodes.VM2030_ArrayIndexOutOfRange
            : ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation);
    }

    private static VMValue GetValue(Executor vm, ScriptInstructionArgument operand) => operand.Type switch
    {
        InstructionArgumentType.Constant => vm.GetConstant(operand.Value),
        InstructionArgumentType.MemoryAddress => vm.GetMemory().GetSlot(operand.Value),
        _ => throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction)
    };
}
