using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.MemoryInstructions;

internal sealed class TypeInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.Type;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 2)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress ||
            c.Args[1].Type != InstructionArgumentType.MemoryAddress)
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        // The numbers of the kinds are part of the file format, so they do not change.
        var kind = vm.GetMemory().GetSlot(c.Args[1].Value).Kind;
        vm.GetMemory().SetSlot(c.Args[0].Value, VMValue.FromInteger((int)kind));
    }
}
