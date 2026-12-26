namespace Cryptex.VM.Execution.Scripts.Validation;

/// <summary>Names a chunk in messages, also when it has only an index.</summary>
internal readonly record struct ChunkPosition(int Index, string? Name)
{
    public override string ToString() => Name is null ? Index.ToString() : $"'{Name}'";
}
