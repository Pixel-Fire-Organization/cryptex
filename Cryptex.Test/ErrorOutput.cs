namespace Cryptex.Test;

/// <summary>
///     Tests that replace a static <see cref="PrintingDelegates" /> member or the console input belong to this
///     collection, because every executor in the process shares them.
/// </summary>
[CollectionDefinition(NAME, DisableParallelization = true)]
public sealed class ErrorOutput
{
    public const string NAME = "Error output";

    internal static string Capture(Action action)
    {
        var original = PrintingDelegates.WriteError;
        var lines = new List<string>();
        PrintingDelegates.WriteError = lines.Add;
        try
        {
            action();
        }
        finally
        {
            PrintingDelegates.WriteError = original;
        }

        return string.Join('\n', lines);
    }
}
