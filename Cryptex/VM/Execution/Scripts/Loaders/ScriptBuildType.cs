namespace Cryptex.VM.Execution.Scripts.Loaders;

/// <summary>The numbers are stored in saved scripts and must not change.</summary>
internal enum ScriptBuildType : byte
{
    Debug = 0,
    Release = 1
}
