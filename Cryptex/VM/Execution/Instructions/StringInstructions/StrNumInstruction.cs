using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.StringInstructions;

internal sealed class StrNumInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.StrNum;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 2)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress ||
            c.Args[1].Type != InstructionArgumentType.MemoryAddress)
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        var text = vm.GetMemory().GetSlot(c.Args[1].Value).AsString();
        if (NumberText.Parse(text, vm.GetMemory().Limits) is { IsUndefined: false } number)
            vm.GetMemory().SetSlot(c.Args[0].Value, number);
        else
            vm.SetError(ErrorCodes.VM2032_TextIsNotANumber);
    }
}
