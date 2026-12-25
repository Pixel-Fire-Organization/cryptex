namespace Cryptex.VM.Execution;

/// <summary>
///     Where a script prints to and reads from. An executor has none unless the host sets <see cref="Executor.Console" />.
/// </summary>
public sealed class ScriptConsole
{
    /// <summary>Input and output of the console of this process.</summary>
    public static ScriptConsole SystemConsole { get; } = new()
    {
        Output = text => Console.WriteLine(text),
        ReadInput = () => Console.In
    };

    /// <summary>Receives the text of each <c>print</c>. Without it <c>print</c> does nothing.</summary>
    public Action<string>? Output { get; init; }

    /// <summary>
    ///     What <c>read</c> and <c>readline</c> read. Without it they report
    ///     <see cref="ErrorCodes.VM2037_NoInputAvailable" /> to the script, as at the end of the input.
    /// </summary>
    public TextReader? Input
    {
        get => ReadInput?.Invoke();
        init => ReadInput = () => value;
    }

    // The input of the process can be redirected at any time, so it is looked up for each instruction.
    private Func<TextReader?>? ReadInput { get; init; }
}
