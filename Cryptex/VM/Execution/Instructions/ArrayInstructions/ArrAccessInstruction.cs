using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.ArrayInstructions;

internal sealed class ArrAccessInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.ArrAccess;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 3)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress ||
            c.Args[1].Type != InstructionArgumentType.MemoryAddress ||
            c.Args[2].Type is not (InstructionArgumentType.MemoryAddress or InstructionArgumentType.Constant))
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        var array = vm.GetMemory().GetSlot(c.Args[1].Value).ArrayContent;
        vm.GetMemory().SetSlot(c.Args[0].Value, array.Items[ArrayOperands.GetIndex(vm, c.Args[2], array)]);
    }
}
