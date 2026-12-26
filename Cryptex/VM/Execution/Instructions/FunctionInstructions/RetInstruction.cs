using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.FunctionInstructions;

internal sealed class RetInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.Ret;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 0)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        vm.Return();
    }
}
