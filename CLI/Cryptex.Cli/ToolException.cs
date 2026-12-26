namespace Cryptex.Cli;

/// <summary>Ends the tool with messages for the user, one per line.</summary>
internal sealed class ToolException(int exitCode, params IReadOnlyList<string> messages) : Exception(string.Join(Environment.NewLine, messages))
{
    internal int ExitCode { get; } = exitCode;

    internal IReadOnlyList<string> Messages { get; } = messages;
}
