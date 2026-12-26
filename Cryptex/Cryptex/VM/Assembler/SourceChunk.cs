using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Assembler;

/// <summary>A chunk while it is assembled. Names stay open until the whole file is read.</summary>
internal sealed class SourceChunk(string name, int index)
{
    internal string Name { get; } = name;

    internal int Index { get; } = index;

    internal List<SourceInstruction> Instructions { get; } = [];

    /// <summary>The instruction index and the place of each label.</summary>
    internal Dictionary<string, (int Instruction, int Line, int Column)> Labels { get; } = [];
}

internal readonly record struct SourceInstruction(OpCodes Code, ScriptInstructionArgument[] Operands, int Line, int Column);

/// <summary>An operand that names a label or a chunk.</summary>
internal readonly record struct OpenName(SourceChunk Chunk, int Instruction, int Operand, string Name, int Line, int Column);
