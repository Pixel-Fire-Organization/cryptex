using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.ArrayInstructions;

internal sealed class ArrCreateInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.ArrCreate;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 2)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress ||
            c.Args[1].Type is not (InstructionArgumentType.MemoryAddress or InstructionArgumentType.Constant))
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        var length = ArrayOperands.GetInteger(vm, c.Args[1]);
        if (length.Sign < 0)
            throw new VMRuntimeException(ErrorCodes.VM2012_InstructionArgumentIsOutOfRange);
        if (length > Array.MaxLength)
            throw new VMRuntimeException(ErrorCodes.VM2024_MemoryLimitExceeded);

        vm.GetMemory().SetSlot(c.Args[0].Value, VMValue.FromArray(vm.GetMemory().CreateArray((int)length)));
    }
}
