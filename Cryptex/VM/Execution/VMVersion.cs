namespace Cryptex.VM.Execution;

/// <summary>A version of the VM, or the version that a script was made for. See Docs/VM/Versions.md.</summary>
public readonly record struct VMVersion(int Major, ushort Minor)
{
    /// <summary>
    ///     A VM runs scripts of its own major version, up to its own minor version. A newer minor version may have
    ///     closed a weakness that this VM still has.
    /// </summary>
    public bool CanRun(VMVersion script) => script.Major == Major && script.Minor <= Minor;

    public override string ToString() => $"{Major}.{Minor}";
}
