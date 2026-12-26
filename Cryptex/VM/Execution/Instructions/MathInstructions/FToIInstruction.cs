using System.Numerics;
using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.MathInstructions;

internal sealed class FToIInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.FToI;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 1)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress)
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        var number = vm.GetMemory().GetSlot(c.Args[0].Value).AsFloat();
        // Cuts the fraction off, as `div` does.
        vm.GetMemory().SetSlot(c.Args[0].Value, VMValue.FromInteger(new BigInteger(number)));
    }
}
