using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using MessagePack;

namespace Cryptex.VM.Execution.Scripts;

[MessagePackObject(true)]
public sealed class ScriptChunk
{
    public ScriptChunk(string chunkName, ScriptInstruction[] instructions)
    {
        ChunkName = chunkName;

        Instructions = new ScriptInstruction[instructions.Length];
        for (var i = 0; i < instructions.Length; i++)
        {
            Instructions[i] = instructions[i];
        }
    }

    public ScriptInstruction[] Instructions { get; set; }
    public string ChunkName { get; set; }

    internal void Execute(Executor vm)
    {
        var ip = 0;
        while (ip < Instructions.Length)
        {
            if (vm.HasExitBeenCalled())
                return;

            var instruction = Instructions[ip];
            var info = instruction.Code.GetInfo(vm.ScriptVersion);
            if (info.Instruction is null)
                throw new VMRuntimeException(ErrorCodes.VM2008_InvalidInstructionFoundInScriptChunk);

            CheckSlots(instruction, vm);
            info.Instruction.Execute(instruction, vm);

            if (vm.TryConsumeJump(out var target))
            {
                if ((uint)target >= (uint)Instructions.Length)
                    throw new VMRuntimeException(ErrorCodes.VM2012_InstructionArgumentIsOutOfRange);
                ip = target;
            }
            else
            {
                ip++;
            }
        }
    }

    // Done here for every instruction, so that none can forget it and a rejected one has changed nothing.
    private static void CheckSlots(ScriptInstruction instruction, Executor vm)
    {
        foreach (var arg in instruction.Args)
            if (arg.Type == InstructionArgumentType.MemoryAddress)
                vm.GetMemory().CheckSlot(arg.Value);
    }
}
