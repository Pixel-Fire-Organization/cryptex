namespace Cryptex.VM.Execution.Scripts.Validation;

/// <summary>
///     A single validation finding produced by <see cref="ScriptValidator" />.
///     <see cref="ChunkName" /> is empty, and <see cref="ChunkIndex" /> and <see cref="InstructionIndex" /> are -1,
///     for script-level errors.
/// </summary>
public readonly struct ScriptValidationError
{
    internal ScriptValidationError(ScriptValidationErrorCode code, string message,
        ChunkPosition? chunk = null, int instructionIndex = -1)
    {
        Code = code;
        Message = message;
        ChunkName = chunk?.Name ?? "";
        ChunkIndex = chunk?.Index ?? -1;
        InstructionIndex = instructionIndex;
    }

    public ScriptValidationErrorCode Code { get; }
    public string Message { get; }

    /// <summary>Also empty if the chunk has no name, as in a release script.</summary>
    public string ChunkName { get; }

    public int ChunkIndex { get; }
    public int InstructionIndex { get; }
}

