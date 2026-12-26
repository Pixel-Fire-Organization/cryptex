namespace JavaScriptTranspiler.Exceptions;

/// <summary>The source is not valid JavaScript. Both positions start at 1.</summary>
public sealed class JavaScriptASTParseException : Exception
{
    public JavaScriptASTParseException(string message, int line, int column, Exception? innerException = null)
        : base($"({line},{column}): {message}", innerException)
    {
        Line = line;
        Column = column;
    }

    public int Line { get; }
    public int Column { get; }
}
