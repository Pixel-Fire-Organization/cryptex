using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.MathInstructions;

internal sealed class PowInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.Pow;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 2)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress ||
            c.Args[1].Type != InstructionArgumentType.MemoryAddress)
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        var number = vm.GetMemory().GetSlot(c.Args[0].Value);
        var exponent = vm.GetMemory().GetSlot(c.Args[1].Value);
        vm.GetMemory().SetSlot(c.Args[0].Value, IntegerMath.Power(number, exponent, vm.GetMemory().Limits.MaxIntegerSize));
    }
}
