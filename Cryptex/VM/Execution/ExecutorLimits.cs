namespace Cryptex.VM.Execution;

/// <summary>
///     What a script may use. The host sets the limits for each executor; a script can neither read nor change them.
///     Loading and validating take the same limits, so that a script is only accepted if it can run.
/// </summary>
public sealed record ExecutorLimits
{
    public const int DEFAULT_HIGHEST_SLOT = 65_535;
    public const long DEFAULT_MAX_FILE_SIZE = 16 * 1024 * 1024;

    public static ExecutorLimits Default { get; } = new();

    /// <summary>
    ///     The highest slot number a script may name. All memory pages up to the highest slot in use are
    ///     allocated, about 48 bytes for each slot.
    /// </summary>
    public int HighestSlot
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    } = DEFAULT_HIGHEST_SLOT;

    /// <summary>The largest script file, in bytes, that is read.</summary>
    public long MaxFileSize
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    } = DEFAULT_MAX_FILE_SIZE;
}
