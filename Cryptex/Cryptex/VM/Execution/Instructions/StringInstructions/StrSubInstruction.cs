using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.Instructions.StringInstructions;

internal sealed class StrSubInstruction : IInstruction
{
    public OpCodes OpCode => OpCodes.StrSub;

    public void Execute(ScriptInstruction c, Executor vm)
    {
        if (c.Args.Length != 4)
            throw new VMRuntimeException(ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction);

        if (c.Args[0].Type != InstructionArgumentType.MemoryAddress ||
            c.Args[1].Type != InstructionArgumentType.MemoryAddress ||
            !IntegerOperand.IsAllowed(c.Args[2]) ||
            !IntegerOperand.IsAllowed(c.Args[3]))
            throw new VMRuntimeException(ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

        var text = vm.GetMemory().GetSlot(c.Args[1].Value).AsString();
        // Both are read before either is checked, so that a wrong kind is always an error of the script.
        var startIsInside = IntegerOperand.TryGetPosition(vm, c.Args[2], text.Length + 1, out var start);
        var endIsInside = IntegerOperand.TryGetPosition(vm, c.Args[3], text.Length + 1, out var end);
        if (!startIsInside || !endIsInside || start > end)
        {
            vm.SetError(ErrorCodes.VM2031_StringPositionOutOfRange);
            return;
        }

        vm.GetMemory().CheckRoomForString(c.Args[0].Value, end - start);
        vm.GetMemory().SetSlot(c.Args[0].Value, VMValue.FromString(text[start..end]));
    }
}
