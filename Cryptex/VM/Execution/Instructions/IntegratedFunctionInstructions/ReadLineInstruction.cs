using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.IntegratedFunctionInstructions;

internal sealed class ReadLineInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.ReadLine;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 1)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress)
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        var memory = vm.GetMemory();
        var input = InputReader.ReadLine((memory.Limits.MaxMemory - memory.UsedBytes) / sizeof(char))
                    ?? throw new VMRuntimeException(ErrorCodes.VM2024_MemoryLimitExceeded);
        memory.SetSlot(c.Args[0].Value, VMValue.FromString(input));
    }
}

