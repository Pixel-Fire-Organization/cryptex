namespace Cryptex.VM.Execution;

/// <summary>The numbers are stored in saved scripts and must not change.</summary>
public enum VMValueKind : byte
{
    Undefined = 0,
    Integer = 1,
    Float = 2,
    String = 3,
}