using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.StringInstructions;

internal sealed class StrCmpInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.StrCmp;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 2)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress ||
            c.Args[1].Type != InstructionArgumentType.MemoryAddress)
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        // By character code, so that the result does not depend on the language of the system.
        var result = string.CompareOrdinal(vm.GetMemory().GetSlot(c.Args[0].Value).AsString(), vm.GetMemory().GetSlot(c.Args[1].Value).AsString());
        vm.SetCompareFlag(result == 0 ? CompareFlag.Equals
                        : result > 0  ? CompareFlag.Greater
                                      : CompareFlag.Less);
    }
}
