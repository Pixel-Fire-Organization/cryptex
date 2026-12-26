namespace Cryptex.VM.Assembler;

/// <summary>A mistake in text assembly.</summary>
/// <param name="Line">From 1, or 0 if the error belongs to no line.</param>
/// <param name="Column">From 1, or 0 if the error belongs to no line.</param>
/// <param name="Message">What is wrong.</param>
public sealed record AssemblyError(int Line, int Column, string Message)
{
    /// <summary>For example <c>(3,5): There is no label 'end'.</c></summary>
    public override string ToString() => Line > 0 ? $"({Line},{Column}): {Message}" : $": {Message}";
}
