using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.ArrayInstructions;

internal sealed class ArrSetInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.ArrSet;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 3)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress ||
            c.Args[1].Type != InstructionArgumentType.MemoryAddress ||
            !IntegerOperand.IsAllowed(c.Args[2]))
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        var array = vm.GetMemory().GetSlot(c.Args[1].Value).ArrayContent;
        if (!IntegerOperand.TryGetPosition(vm, c.Args[2], array.Items.Length, out var index))
            throw new VMRuntimeException(ErrorCodes.VM2030_ArrayIndexOutOfRange);

        vm.GetMemory().SetElement(array, index, vm.GetMemory().GetSlot(c.Args[0].Value));
    }
}
