using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.IntegratedFunctionInstructions;

internal sealed class ReadInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.Read;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 1)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress)
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        var character = vm.Console?.Input?.Read() ?? -1;
        if (character < 0)
        {
            vm.SetError(ErrorCodes.VM2037_NoInputAvailable);
            return;
        }

        vm.GetMemory().SetSlot(c.Args[0].Value, VMValue.FromInteger(character));
    }
}
