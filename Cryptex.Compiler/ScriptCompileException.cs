namespace Cryptex.Compiler;

/// <summary>The source is valid in its language, but cannot be translated.</summary>
public sealed class ScriptCompileException : Exception
{
    public ScriptCompileException(string message, CodeLocation location)
        : base($"({location.Line},{location.Column}): {message}")
        => Location = location;

    public CodeLocation Location { get; }
    public int Line => Location.Line;
    public int Column => Location.Column;
}
