namespace Cryptex.VM.Execution;

/// <summary>
///     What a script may use. The host sets the limits for each executor; a script can neither read nor change them.
///     Loading and validating take the same limits, so that a script is only accepted if it can run.
/// </summary>
public sealed record ExecutorLimits
{
    public const int DEFAULT_HIGHEST_SLOT = 65_535;
    public const long DEFAULT_MAX_FILE_SIZE = 16 * 1024 * 1024;
    public const long DEFAULT_MAX_MEMORY = 64 * 1024 * 1024;
    public const int DEFAULT_MAX_INTEGER_SIZE = 8 * 1024;
    public const int DEFAULT_MAX_CALL_DEPTH = 1_000;
    public const int DEFAULT_MAX_CALL_ARGUMENTS = 255;

    public static readonly TimeSpan DefaultMaxWaitTime = TimeSpan.FromMinutes(1);

    // Every number that fits in a long has to work, whatever the host sets.
    private const int SMALLEST_MAX_INTEGER_SIZE = sizeof(long);

    public static ExecutorLimits Default { get; } = new();

    /// <summary>
    ///     The highest slot number a chunk may name. All memory pages up to the highest slot in use are
    ///     allocated, about 40 bytes for each slot.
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

    /// <summary>The bytes that the slots of one script and their content may take during a run.</summary>
    public long MaxMemory
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    } = DEFAULT_MAX_MEMORY;

    /// <summary>
    ///     The largest integer, in bytes. It also limits how long one instruction takes, because the time to multiply
    ///     or print grows faster than the size.
    /// </summary>
    public int MaxIntegerSize
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, SMALLEST_MAX_INTEGER_SIZE);
            field = value;
        }
    } = DEFAULT_MAX_INTEGER_SIZE;

    /// <summary>How many calls may be open at the same time. 0 means that a script cannot call at all.</summary>
    public int MaxCallDepth
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    } = DEFAULT_MAX_CALL_DEPTH;

    /// <summary>The arguments that one call may have.</summary>
    public int MaxCallArguments
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    } = DEFAULT_MAX_CALL_ARGUMENTS;

    /// <summary>
    ///     The instructions that one run may execute. By default there is no limit in practice, so a host that runs
    ///     untrusted scripts should set one, or cancel the run.
    /// </summary>
    public long MaxInstructions
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    } = long.MaxValue;

    /// <summary>The time that all <c>nop</c> instructions of one run may wait together.</summary>
    public TimeSpan MaxWaitTime
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            field = value;
        }
    } = DefaultMaxWaitTime;

    /// <summary>
    ///     No integer within the limit has more characters, including the sign. Checked before text is parsed, because
    ///     parsing a very long number takes long too.
    /// </summary>
    internal int MaxIntegerTextLength => (int)Math.Min(int.MaxValue, MaxIntegerSize * 8 * Math.Log10(2) + 2);
}
