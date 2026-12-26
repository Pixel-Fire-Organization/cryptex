using Cryptex.Exceptions;
using Cryptex.VM.Execution.Instructions.StringInstructions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.MathInstructions;

internal sealed class IToFInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.IToF;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 1)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress)
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        var number = vm.GetMemory().GetSlot(c.Args[0].Value).AsInteger();
        if (!NumberText.TryConvert(number, out var result))
        {
            vm.SetError(ErrorCodes.VM2040_IntegerOutsideFloatRange);
            return;
        }

        vm.GetMemory().SetSlot(c.Args[0].Value, VMValue.FromFloat(result));
    }
}
