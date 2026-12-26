namespace Cryptex.Cli;

/// <summary>What the tool returns when it fails. <c>run</c> otherwise returns the exit code of the script.</summary>
public static class ExitCodes
{
    public const int SUCCESS = 0;
    public const int WRONG_ARGUMENTS = 1;

    /// <summary>A file cannot be read or written.</summary>
    public const int FILE_ERROR = 2;

    /// <summary>The source has errors, or the script was refused before it ran.</summary>
    public const int REFUSED = 3;
    public const int RUNTIME_ERROR = 4;

    /// <summary>The exit code of the script does not fit in 32 bits.</summary>
    public const int RESULT_OUT_OF_RANGE = 5;
}
