namespace JavaScriptTranspiler.Compilation;

public sealed class ScriptCompileException : Exception
{
    public ScriptCompileException(string message, int line, int column)
        : base($"({line},{column}): {message}")
    {
        Line = line;
        Column = column;
    }

    public int Line { get; }
    public int Column { get; }
}
