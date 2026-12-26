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

    /// <summary>
    ///     The names of the chunks that <c>call</c> instructions refer to, by the index of the instruction. The composer
    ///     looks them up when it builds the script. <c>null</c> if there are none.
    /// </summary>
    internal string?[]? CalledNames { get; init; }

    internal ScriptChunk WithInstructions(ScriptInstruction[] instructions, string?[]? calledNames = null)
        => new(ChunkName, instructions) { DebugData = DebugData, CalledNames = calledNames };

    internal SourcePosition? FindSource(int instruction)
    {
        SourcePosition? found = null;
        foreach (var position in DebugData?.Positions ?? [])
            if (position.Instruction <= instruction && !(found?.Instruction > position.Instruction))
                found = position;
        return found;
    }
}
