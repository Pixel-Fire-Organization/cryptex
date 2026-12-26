using System.Numerics;
using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.MathInstructions;

internal sealed class IToFInstruction : IInstruction
{
    private static readonly BigInteger s_largestFloat = new(decimal.MaxValue);

    public OpCodes OpCode => OpCodes.IToF;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 1)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress)
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        var number = vm.GetMemory().GetSlot(c.Args[0].Value).AsInteger();
        // Every integer in this range is exact in a decimal.
        if (BigInteger.Abs(number) > s_largestFloat)
        {
            vm.SetError(ErrorCodes.VM2040_IntegerOutsideFloatRange);
            return;
        }

        vm.GetMemory().SetSlot(c.Args[0].Value, VMValue.FromFloat((decimal)number));
    }
}
