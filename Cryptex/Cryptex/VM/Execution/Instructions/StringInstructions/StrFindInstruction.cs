using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.StringInstructions;

internal sealed class StrFindInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.StrFind;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 3)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress ||
            c.Args[1].Type != InstructionArgumentType.MemoryAddress ||
            c.Args[2].Type != InstructionArgumentType.MemoryAddress)
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        var text = vm.GetMemory().GetSlot(c.Args[1].Value).AsString();
        var searched = vm.GetMemory().GetSlot(c.Args[2].Value).AsString();
        vm.GetMemory().SetSlot(c.Args[0].Value, VMValue.FromInteger(TextSearch.Find(text, searched, vm.GetMemory())));
    }
}
