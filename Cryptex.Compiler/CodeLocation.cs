namespace Cryptex.Compiler;

/// <summary>A place in the source. Both numbers start at 1.</summary>
public readonly record struct CodeLocation(int Line, int Column);
