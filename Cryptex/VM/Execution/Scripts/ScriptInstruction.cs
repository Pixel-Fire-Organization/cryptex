using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.VM.Execution.Scripts;

public struct ScriptInstruction
{
    public OpCodes Code { get; set; }
    public ScriptInstructionArgument[] Args { get; set; }

    public ScriptInstruction()
    {
        Code = OpCodes.Crash;
        Args = [];
    }

    public ScriptInstruction(OpCodes code)
    {
        Code = code;
        Args = [];
    }

    public ScriptInstruction(OpCodes code, ScriptInstructionArgument[] args)
    {
        Code = code;
        Args = args;
    }
}