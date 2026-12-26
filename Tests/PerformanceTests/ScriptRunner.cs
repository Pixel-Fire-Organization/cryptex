using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.Benchmarks;

/// <summary>
///     Shared helpers for building and executing benchmark scripts.
///     All benchmark classes use these instead of duplicating the same private methods.
/// </summary>
internal static class ScriptRunner
{
    // Often enough that the instructions take most of the time, and not the creation of the executor.
    private const int REPETITIONS = 1_000;

    internal static bool Run(Script script, ScriptConsole? console = null)
    {
        var executor = new Executor(script) { Console = console };
        return executor.ExecuteScript()
            ? true
            : throw new InvalidOperationException($"The benchmark failed: {executor.LastError}");
    }

    /// <summary>Repeats the instructions. A label behind the last one leads to the next repetition.</summary>
    internal static Script BuildRepeated(string name, VMValue[] constants, params ScriptInstruction[] instructions)
        => Build(name, constants,
        [
            .. Enumerable.Range(0, REPETITIONS).SelectMany(round => instructions.Select(instruction => new ScriptInstruction(instruction.Code,
                [.. instruction.Args.Select(argument => argument.Type is InstructionArgumentType.Label
                    ? Label(argument.Value + round * instructions.Length)
                    : argument)])))
        ]);

    internal static Script Build(string name, VMValue[] constants, params ScriptInstruction[] instructions)
    {
        return Validate(new Script(name, [Chunk("main", instructions)], constants));
    }

    internal static ScriptChunk Chunk(string name, params ScriptInstruction[] instructions)
        => new(name, [.. instructions, new ScriptInstruction(OpCodes.Ret)]);

    internal static Script Validate(Script script)
    {
        var result = ScriptValidator.Validate(script);
        return result.IsValid
            ? script
            : throw new InvalidOperationException($"The benchmark {script.ScriptName} is not valid: {result.Errors[0].Message}");
    }

    internal static ScriptInstructionArgument Mem(int slot)
        => new(slot, InstructionArgumentType.MemoryAddress);

    internal static ScriptInstructionArgument Const(int index)
        => new(index, InstructionArgumentType.Constant);

    internal static ScriptInstructionArgument Label(int instructionIndex)
        => new(instructionIndex, InstructionArgumentType.Label);
}
