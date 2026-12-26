using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.VM.Execution.Scripts;

public sealed class ScriptChunk
{
    public ScriptChunk(string? chunkName, ScriptInstruction[] instructions)
    {
        ChunkName = chunkName;

        Instructions = new ScriptInstruction[instructions.Length];
        for (var i = 0; i < instructions.Length; i++)
        {
            Instructions[i] = instructions[i];
        }
    }

    public ScriptInstruction[] Instructions { get; set; }

    /// <summary><c>null</c> in a script from a release file. Chunks are found by their index.</summary>
    public string? ChunkName { get; set; }

    /// <summary><c>null</c> if the front end gave none, and in a script from a release file.</summary>
    public ChunkDebugData? DebugData { get; set; }

    internal void Execute(Executor vm)
    {
        var opCodes = OpCodeInfo.Table;
        var ip = 0;
        while (ip < Instructions.Length)
        {
            if (vm.HasExitBeenCalled())
                return;

            vm.InstructionIndex = ip;
            var instruction = Instructions[ip];
            var implementation = opCodes[(byte)instruction.Code].Instruction;
            if (implementation is null)
                throw new VMRuntimeException(ErrorCodes.VM2008_InvalidInstructionFoundInScriptChunk);

            CheckSlots(instruction, vm);
            implementation.Execute(instruction, vm);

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

    internal SourcePosition? FindSource(int instruction)
    {
        SourcePosition? found = null;
        foreach (var position in DebugData?.Positions ?? [])
            if (position.Instruction <= instruction && !(found?.Instruction > position.Instruction))
                found = position;
        return found;
    }

    // Done here for every instruction, so that none can forget it and a rejected one has changed nothing.
    private static void CheckSlots(ScriptInstruction instruction, Executor vm)
    {
        foreach (var arg in instruction.Args)
            if (arg.Type == InstructionArgumentType.MemoryAddress)
                vm.GetMemory().CheckSlot(arg.Value);
    }
}
