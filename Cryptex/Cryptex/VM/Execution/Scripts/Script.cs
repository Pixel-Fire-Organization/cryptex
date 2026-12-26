using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Hooks;

namespace Cryptex.VM.Execution.Scripts;

/// <summary>
///     Top-level container for a Cryptex script.
///     Holds the named <see cref="ScriptChunk" /> array, the pre-parsed
///     <see cref="ConstantsBlock" />, and execution metadata.
/// </summary>
public sealed class Script
{
    public Script()
        : this("DEFAULT_SCRIPT", Executor.VM_VERSION, "main", [], [])
    {
    }

    public Script(string scriptName, ScriptChunk[] chunks)
        : this(scriptName, Executor.VM_VERSION, "main", chunks, [])
    {
    }

    public Script(string scriptName, ScriptChunk[] chunks, VMValue[] constants)
        : this(scriptName, Executor.VM_VERSION, "main", chunks, constants)
    {
    }

    /// <summary>Starts at the chunk with the given name. The validator reports a name that no chunk has.</summary>
    public Script(string? scriptName, VMVersion vmVersion, string entryPointName, ScriptChunk[] chunks, VMValue[] constants)
        : this(scriptName, vmVersion, FindChunk(chunks, entryPointName), chunks, constants)
    {
    }

    public Script(string? scriptName, VMVersion vmVersion, int entryPoint, ScriptChunk[] chunks, VMValue[] constants)
    {
        ScriptName = scriptName;
        EntryPoint = entryPoint;
        VMVersion = vmVersion;
        Chunks = [.. chunks];
        ConstantsBlock = new ConstantsBlock(constants);
    }

    public VMVersion VMVersion
    {
        get;
        set
        {
            field = value;
            IsValidated = false;
        }
    }

    /// <summary>The kind of file that the script was loaded from. A script made in memory is a debug script.</summary>
    public ScriptBuildType BuildType { get; internal init; }

    /// <summary><c>null</c> in a script from a release file.</summary>
    public string? ScriptName { get; set; }

    /// <summary>The index of the chunk where the script starts, or -1 if there is none.</summary>
    public int EntryPoint
    {
        get;
        set
        {
            field = value;
            IsValidated = false;
        }
    }

    public ScriptChunk[] Chunks
    {
        get;
        set
        {
            field = value;
            IsValidated = false;
        }
    }

    /// <summary>
    ///     The hooks that the script may call. <c>exec</c> names one by its index in this list, so this is everything
    ///     that a script can reach outside of the VM.
    /// </summary>
    public IReadOnlyList<HookSignature> Hooks
    {
        get;
        set
        {
            field = [.. value];
            IsValidated = false;
        }
    } = [];

    internal ConstantsBlock ConstantsBlock { get; }

    /// <summary>
    ///     Set by the validator, because the executor refuses other scripts. Changes inside a chunk are not noticed, so
    ///     the checks during a run are still needed.
    /// </summary>
    internal bool IsValidated { get; set; }

    /// <returns>
    ///     The index of the chunk with that name, or -1. Always -1 in a script from a release file, which has no names.
    /// </returns>
    public int FindChunk(string chunkName) => FindChunk(Chunks, chunkName);

    // A chunk may be null in a damaged file. The validator reports it.
    private static int FindChunk(ScriptChunk?[] chunks, string? chunkName)
        => chunkName is null ? -1 : Array.FindIndex(chunks, chunk => chunk?.ChunkName == chunkName);

    internal bool HasChunk(int index) => (uint)index < (uint)Chunks.Length;
}
