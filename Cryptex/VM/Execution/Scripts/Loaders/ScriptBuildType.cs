namespace Cryptex.VM.Execution.Scripts.Loaders;

/// <summary>The numbers are stored in saved scripts and must not change.</summary>
public enum ScriptBuildType : byte
{
    /// <summary>For development. Contains names.</summary>
    Debug = 0,

    /// <summary>For distribution. Signed, and without names.</summary>
    Release = 1
}
