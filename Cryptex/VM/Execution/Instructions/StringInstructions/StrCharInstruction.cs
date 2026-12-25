using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.StringInstructions;

internal sealed class StrCharInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.StrChar;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 3)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress ||
            c.Args[1].Type != InstructionArgumentType.MemoryAddress ||
            !IntegerOperand.IsAllowed(c.Args[2]))
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        var text = vm.GetMemory().GetSlot(c.Args[1].Value).AsString();
        if (!IntegerOperand.TryGetPosition(vm, c.Args[2], text.Length, out var position))
        {
            vm.SetError(ErrorCodes.VM2031_StringPositionOutOfRange);
            return;
        }

        vm.GetMemory().SetSlot(c.Args[0].Value, VMValue.FromInteger(text[position]));
    }
}
