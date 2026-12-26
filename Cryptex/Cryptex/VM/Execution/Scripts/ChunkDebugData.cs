namespace Cryptex.VM.Execution.Scripts;

/// <summary>
///     What a front end knows about a chunk beyond its code. The VM does not use it, release files do not contain it,
///     and nothing checks that the numbers fit the chunk.
/// </summary>
public sealed record ChunkDebugData
{
    /// <summary>Each position holds from its instruction up to the next entry.</summary>
    public IReadOnlyList<SourcePosition> Positions { get; init; } = [];

    /// <summary>The names of instruction indexes.</summary>
    public IReadOnlyList<DebugName> Labels { get; init; } = [];

    /// <summary>The names of slots.</summary>
    public IReadOnlyList<DebugName> Variables { get; init; } = [];
}

/// <param name="Instruction">The index of the first instruction that was made from this place.</param>
/// <param name="Line">The line in the source, from 1.</param>
/// <param name="Column">The column in the source, from 1.</param>
public readonly record struct SourcePosition(int Instruction, int Line, int Column);

/// <param name="Number">An instruction index or a slot.</param>
/// <param name="Name">The name in the source.</param>
public readonly record struct DebugName(int Number, string Name);
