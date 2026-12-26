namespace Cryptex.VM.Execution.Scripts.Loaders;

/// <summary>Which script files the loader accepts. By default none, because it knows no key.</summary>
public sealed record ScriptLoadOptions
{
    public static ScriptLoadOptions Default { get; } = new();

    /// <summary>The limits of the executor that will run the script.</summary>
    public ExecutorLimits Limits { get; init; } = ExecutorLimits.Default;

    /// <summary>
    ///     A signed file is accepted if one of these keys fits. To replace a key, ship the old and the new one until
    ///     all files are signed with the new one.
    /// </summary>
    public IReadOnlyList<ScriptPublicKey> PublicKeys { get; init; } = [];

    /// <summary>
    ///     Also accept debug files, which may be unsigned. Only for development: anyone can change a release file,
    ///     mark it as debug and remove its signature.
    /// </summary>
    public bool AllowDebugScripts { get; init; }
}
