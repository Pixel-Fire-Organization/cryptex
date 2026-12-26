using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Test;

/// <summary>
///     Factory helpers for building <see cref="ScriptInstructionArgument" /> values
///     and assembling <see cref="Script" /> instances in tests.
/// </summary>
internal static class Args
{
    internal static ScriptInstructionArgument Mem(int slot)
        => new(slot, InstructionArgumentType.MemoryAddress);

    internal static ScriptInstructionArgument Const(int index)
        => new(index, InstructionArgumentType.Constant);

    internal static ScriptInstructionArgument Label(int instructionIndex)
        => new(instructionIndex, InstructionArgumentType.Label);

    internal static Script Build(string name, VMValue[] constants, params ScriptInstruction[] instructions)
    {
        return new Script(name, [Chunk("main", instructions)], constants);
    }

    internal static ScriptInstruction Ret { get; } = new(OpCodes.Ret);

    /// <summary>A chunk that ends with <c>ret</c>. It is added if the last instruction is another one.</summary>
    internal static ScriptChunk Chunk(string name, ScriptInstruction[] instructions, ChunkDebugData? debugData = null)
        => new(name, instructions.LastOrDefault().Code == OpCodes.Ret ? instructions : [.. instructions, Ret])
        {
            DebugData = debugData
        };
}

