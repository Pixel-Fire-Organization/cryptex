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
            !IntegerOperand.IsAllowed(c.Args[1]))
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        var length = IntegerOperand.GetLength(vm, c.Args[1], Array.MaxLength);
        vm.GetMemory().SetSlot(c.Args[0].Value, VMValue.FromArray(vm.GetMemory().CreateArray(length)));
    }
}
