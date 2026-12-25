using Cryptex.VM.Execution;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Composition;

public sealed class ScriptChunkComposer
{
    private string? m_name;
    private readonly List<ScriptInstruction> m_instructions;

    // One entry for each instruction: the name of the chunk that it calls, or null.
    private readonly List<string?> m_calledNames = [];
    private readonly List<SourcePosition> m_positions = [];
    private readonly List<DebugName> m_labels = [];
    private readonly List<DebugName> m_variables = [];

    public ScriptChunkComposer(string? chunkName)
    {
        m_name = chunkName;
        m_instructions = [];
    }

    internal static ScriptChunkComposer FromExisting(ScriptChunk chunk)
    {
        var composer = new ScriptChunkComposer(chunk.ChunkName);
        foreach (var instruction in chunk.Instructions)
            composer.m_instructions.Add(instruction);
        composer.m_calledNames.AddRange(chunk.CalledNames ?? new string?[chunk.Instructions.Length]);

        if (chunk.DebugData is { } debugData)
        {
            composer.m_positions.AddRange(debugData.Positions);
            composer.m_labels.AddRange(debugData.Labels);
            composer.m_variables.AddRange(debugData.Variables);
        }

        return composer;
    }

    public int Count => m_instructions.Count;

    public ScriptChunkComposer WithName(string chunkName)
    {
        m_name = chunkName;
        return this;
    }

    public ScriptChunkComposer Emit(OpCodes opCode, params ScriptInstructionArgument[] args)
    {
        return Emit(new ScriptInstruction(opCode, args));
    }

    /// <summary>
    ///     Emits a <c>call</c> to a chunk that may be added later. <see cref="ScriptComposer.Build" /> looks it up. If the
    ///     script has no chunk with that name, the validator reports the call.
    /// </summary>
    public ScriptChunkComposer EmitCall(int resultSlot, string chunkName)
    {
        Emit(OpCodes.Call, new ScriptInstructionArgument(resultSlot, InstructionArgumentType.MemoryAddress),
            new ScriptInstructionArgument(-1, InstructionArgumentType.Label));
        m_calledNames[^1] = chunkName;
        return this;
    }

    public ScriptChunkComposer Emit(ScriptInstruction instruction)
    {
        m_instructions.Add(instruction);
        m_calledNames.Add(null);
        return this;
    }

    /// <summary>Emits an <c>exec</c> of a hook that was declared with <see cref="ScriptComposer.DeclareHook(string)" />.</summary>
    public ScriptChunkComposer EmitExec(int resultSlot, int hook)
        => Emit(OpCodes.Exec, new ScriptInstructionArgument(resultSlot, InstructionArgumentType.MemoryAddress),
            new ScriptInstructionArgument(hook, InstructionArgumentType.External));

    public ScriptChunkComposer InsertAt(int index, ScriptInstruction instruction)
    {
        m_instructions.Insert(index, instruction);
        m_calledNames.Insert(index, null);
        return this;
    }

    public ScriptChunkComposer ReplaceAt(int index, ScriptInstruction instruction)
    {
        m_instructions[index] = instruction;
        m_calledNames[index] = null;
        return this;
    }

    public ScriptChunkComposer RemoveAt(int index)
    {
        m_instructions.RemoveAt(index);
        m_calledNames.RemoveAt(index);
        return this;
    }

    /// <summary>Says where in the source the following instructions come from. Only debug files keep this.</summary>
    public ScriptChunkComposer MarkSource(int line, int column)
    {
        // A statement that starts with another one marks the same instruction twice. The inner place is more exact.
        if (m_positions.Count > 0 && m_positions[^1].Instruction == Count)
            m_positions.RemoveAt(m_positions.Count - 1);
        m_positions.Add(new SourcePosition(Count, line, column));
        return this;
    }

    /// <summary>Names the next instruction. Only debug files keep this.</summary>
    public ScriptChunkComposer NameLabel(string name)
    {
        m_labels.Add(new DebugName(Count, name));
        return this;
    }

    /// <summary>Names a slot. Only debug files keep this.</summary>
    public ScriptChunkComposer NameVariable(int slot, string name)
    {
        m_variables.Add(new DebugName(slot, name));
        return this;
    }

    public ScriptInstruction this[int index] => m_instructions[index];

    public ScriptChunk Build() => new(m_name, [.. m_instructions])
    {
        DebugData = m_positions.Count + m_labels.Count + m_variables.Count == 0
            ? null
            : new ChunkDebugData { Positions = [.. m_positions], Labels = [.. m_labels], Variables = [.. m_variables] },
        CalledNames = m_calledNames.Any(name => name is not null) ? [.. m_calledNames] : null
    };
}

