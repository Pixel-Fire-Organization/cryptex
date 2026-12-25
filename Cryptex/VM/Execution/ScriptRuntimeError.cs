using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution;

/// <summary>Why a run failed, and where.</summary>
public sealed record ScriptRuntimeError
{
    public required ErrorCodes Code { get; init; }

    public required string Message { get; init; }

    /// <summary>The chunk that was running, or -1 if the script was refused before it ran.</summary>
    public int ChunkIndex { get; init; } = -1;

    /// <summary><c>null</c> if the chunk has no name, as in a release script.</summary>
    public string? ChunkName { get; init; }

    /// <summary>The instruction that failed, or -1 if none ran.</summary>
    public int InstructionIndex { get; init; } = -1;

    /// <summary>The place in the source, if the script contains debug data.</summary>
    public SourcePosition? Source { get; init; }

    /// <summary>The .NET exception behind an unexpected error.</summary>
    public Exception? Cause { get; init; }

    public override string ToString()
    {
        var text = $"{(int)Code} | {Message}";
        if (ChunkIndex >= 0 && InstructionIndex >= 0)
            text += $" In chunk {(ChunkName is null ? ChunkIndex : $"'{ChunkName}'")} at instruction {InstructionIndex}.";
        if (Source is { } source)
            text += $" Source: line {source.Line}, column {source.Column}.";
        return text;
    }
}
