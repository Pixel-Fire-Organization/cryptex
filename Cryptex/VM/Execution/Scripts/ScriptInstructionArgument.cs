namespace Cryptex.VM.Execution.Scripts;

public sealed class ScriptInstructionArgument
{
    public ScriptInstructionArgument(int value, InstructionArgumentType type)
    {
        Value = value;
        Type = type;
    }

    public static ScriptInstructionArgument Default { get; } = new(0, InstructionArgumentType.Empty);

    public int Value { get; }
    public InstructionArgumentType Type { get; }
}