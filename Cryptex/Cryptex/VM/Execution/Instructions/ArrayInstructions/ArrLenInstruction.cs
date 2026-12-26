using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.ArrayInstructions;

internal sealed class ArrLenInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.ArrLen;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 2)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress ||
            c.Args[1].Type != InstructionArgumentType.MemoryAddress)
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        var length = vm.GetMemory().GetSlot(c.Args[1].Value).ArrayContent.Items.Length;
        vm.GetMemory().SetSlot(c.Args[0].Value, VMValue.FromInteger(length));
    }
}
