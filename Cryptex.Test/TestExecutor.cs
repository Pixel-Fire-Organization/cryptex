using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.Test;

/// <summary>Runs scripts that the validator would refuse, to test the checks that are made during a run.</summary>
internal static class TestExecutor
{
    // Validates the script without its instructions. The executor does not notice changes inside a chunk.
    internal static Executor Create(Script script, ExecutorLimits? limits = null)
    {
        var instructions = script.Chunks.Select(chunk => chunk.Instructions).ToArray();
        foreach (var chunk in script.Chunks)
            chunk.Instructions = [];

        Assert.True(ScriptValidator.Validate(script).IsValid);

        for (var i = 0; i < instructions.Length; i++)
            script.Chunks[i].Instructions = instructions[i];
        return new Executor(script, limits);
    }
}
