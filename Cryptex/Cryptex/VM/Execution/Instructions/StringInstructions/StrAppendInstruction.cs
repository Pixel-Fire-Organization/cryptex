using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.StringInstructions;

internal sealed class StrAppendInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.StrAppend;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 2)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress ||
            c.Args[1].Type != InstructionArgumentType.MemoryAddress)
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        var start = vm.GetMemory().GetSlot(c.Args[0].Value).AsString();
        var end = vm.GetMemory().GetSlot(c.Args[1].Value).AsString();
        vm.GetMemory().CheckRoomForString(c.Args[0].Value, (long)start.Length + end.Length);
        vm.GetMemory().SetSlot(c.Args[0].Value, VMValue.FromString(start + end));
    }
}
