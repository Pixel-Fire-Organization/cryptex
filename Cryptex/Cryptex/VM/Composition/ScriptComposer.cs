using Cryptex.VM.Execution;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;
using Cryptex.VM.Hooks;

namespace Cryptex.VM.Composition;

public sealed class ScriptComposer
{
    private string? m_name;

    // The name wins. It is looked up in Build, because chunks may still be added or removed.
    private string? m_entryPoint;
    private int m_entryPointIndex = -1;
    private VMVersion m_vmVersion;
    private readonly List<ScriptChunk> m_chunks;
    private readonly List<VMValue> m_constants;
    private readonly List<HookSignature> m_hooks = [];

    private ScriptComposer(string? name)
    {
        m_name = name;
        m_entryPoint = "main";
        m_vmVersion = Executor.VM_VERSION;
        m_chunks = [];
        m_constants = [];
    }

    public static ScriptComposer Create(string name = "script") => new(name);

    public static ScriptComposer FromExisting(Script script)
    {
        var composer = new ScriptComposer(script.ScriptName)
        {
            m_entryPoint = script.Chunks.ElementAtOrDefault(script.EntryPoint)?.ChunkName,
            m_entryPointIndex = script.EntryPoint,
            m_vmVersion = script.VMVersion
        };

        foreach (var chunk in script.Chunks)
            composer.m_chunks.Add(chunk);

        var constantCount = script.ConstantsBlock.Count;
        for (var i = 0; i < constantCount; i++)
            composer.m_constants.Add(script.ConstantsBlock.Get(i));

        composer.m_hooks.AddRange(script.Hooks);

        return composer;
    }

    public ScriptComposer WithName(string name)
    {
        m_name = name;
        return this;
    }

    public ScriptComposer WithEntryPoint(string entryPoint)
    {
        m_entryPoint = entryPoint;
        return this;
    }

    public ScriptComposer WithVmVersion(VMVersion version)
    {
        m_vmVersion = version;
        return this;
    }

    public int ConstantCount => m_constants.Count;

    public int AddConstant(VMValue value)
    {
        m_constants.Add(value);
        return m_constants.Count - 1;
    }

    public VMValue GetConstant(int index) => m_constants[index];

    public ScriptComposer RemoveConstant(int index)
    {
        m_constants.RemoveAt(index);
        return this;
    }

    /// <summary>
    ///     Declares a hook, for example <c>Player::Heal(int) -> int</c>, unless the script already has the same declaration.
    /// </summary>
    /// <returns>The index of the hook, for <see cref="ScriptChunkComposer.EmitExec" />.</returns>
    /// <exception cref="FormatException">The text is not a signature.</exception>
    public int DeclareHook(string signature) => DeclareHook(HookSignature.Parse(signature));

    /// <inheritdoc cref="DeclareHook(string)" />
    public int DeclareHook(HookSignature signature)
    {
        var index = m_hooks.IndexOf(signature);
        if (index >= 0)
            return index;

        m_hooks.Add(signature);
        return m_hooks.Count - 1;
    }

    public bool HasChunk(string chunkName) => m_chunks.Any(chunk => chunk.ChunkName == chunkName);

    public ScriptComposer AddChunk(ScriptChunk chunk)
    {
        m_chunks.Add(chunk);
        return this;
    }

    public ScriptComposer AddChunk(string chunkName, Action<ScriptChunkComposer> configure)
    {
        var chunkComposer = new ScriptChunkComposer(chunkName);
        configure(chunkComposer);
        m_chunks.Add(chunkComposer.Build());
        return this;
    }

    /// <summary>Removes a chunk. Calls to it become invalid, and the validator reports them.</summary>
    public ScriptComposer RemoveChunk(string chunkName)
    {
        for (var i = 0; i < m_chunks.Count; i++)
        {
            if (m_chunks[i].ChunkName != chunkName) continue;
            m_chunks.RemoveAt(i);
            RenumberCalls(i);
            if (i == m_entryPointIndex)
                m_entryPointIndex = -1;
            else if (i < m_entryPointIndex)
                m_entryPointIndex--;
            return this;
        }

        return this;
    }

    public ScriptComposer ReplaceChunk(string chunkName, Action<ScriptChunkComposer> configure)
    {
        ScriptChunk? existing = null;
        var index = -1;
        for (var i = 0; i < m_chunks.Count; i++)
        {
            if (m_chunks[i].ChunkName != chunkName) continue;
            existing = m_chunks[i];
            index = i;
            break;
        }

        var chunkComposer = existing is not null
            ? ScriptChunkComposer.FromExisting(existing)
            : new ScriptChunkComposer(chunkName);

        configure(chunkComposer);

        if (index >= 0)
            m_chunks[index] = chunkComposer.Build();
        else
            m_chunks.Add(chunkComposer.Build());

        return this;
    }

    public Script Build()
    {
        ScriptChunk[] chunks = [.. m_chunks.Select(ResolveCalls)];
        return m_entryPoint is null
            ? new Script(m_name, m_vmVersion, m_entryPointIndex, chunks, [.. m_constants]) { Hooks = m_hooks }
            : new Script(m_name, m_vmVersion, m_entryPoint, chunks, [.. m_constants]) { Hooks = m_hooks };
    }

    private ScriptChunk ResolveCalls(ScriptChunk chunk)
    {
        if (chunk.CalledNames is not { } names)
            return chunk;

        return chunk.WithInstructions([.. chunk.Instructions.Select((instruction, i) => names[i] is { } name
            ? CallTo(instruction, m_chunks.FindIndex(other => other.ChunkName == name))
            : instruction)]);
    }

    // Changes copies, because the chunks may belong to a script that was already validated.
    private void RenumberCalls(int removed)
    {
        for (var i = 0; i < m_chunks.Count; i++)
        {
            var chunk = m_chunks[i];
            if (chunk.Instructions.Any(instruction => instruction.Code == OpCodes.Call))
                m_chunks[i] = chunk.WithInstructions([.. chunk.Instructions.Select(Renumber)], chunk.CalledNames);
        }

        ScriptInstruction Renumber(ScriptInstruction instruction)
        {
            if (instruction.Code != OpCodes.Call || instruction.Args is not [_, { Type: InstructionArgumentType.Label } target])
                return instruction;

            return CallTo(instruction, target.Value == removed ? -1 : target.Value > removed ? target.Value - 1 : target.Value);
        }
    }

    private static ScriptInstruction CallTo(ScriptInstruction call, int chunk)
        => new(OpCodes.Call, [call.Args[0], new ScriptInstructionArgument(chunk, InstructionArgumentType.Label)]);
}
