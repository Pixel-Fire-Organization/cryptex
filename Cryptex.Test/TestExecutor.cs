using Cryptex.VM.Execution.Scripts.Validation;
using Cryptex.VM.Hooks;

namespace Cryptex.Test;

/// <summary>Runs scripts that the validator would refuse, to test the checks that are made during a run.</summary>
internal static class TestExecutor
{
    internal static ScriptConsole Input(string text) => new() { Input = new StringReader(text) };

    // Validates the script without its instructions. The executor does not notice changes inside a chunk.
    internal static Executor Create(Script script, ExecutorLimits? limits = null, ScriptConsole? console = null)
    {
        var instructions = script.Chunks.Select(chunk => chunk.Instructions).ToArray();
        foreach (var chunk in script.Chunks)
            chunk.Instructions = [Args.Ret];

        Assert.True(ScriptValidator.Validate(script).IsValid);

        for (var i = 0; i < instructions.Length; i++)
            script.Chunks[i].Instructions = instructions[i];

        var executor = new Executor(script, limits) { Console = console };
        var hooks = new HookRegistry();
        foreach (var hook in script.Hooks)
            hooks.Register(new EmptyHook(hook));
        Assert.Empty(executor.Attach(hooks));
        return executor;
    }

    private sealed class EmptyHook(HookSignature signature) : Hook(signature)
    {
        protected override VMValue Execute(ReadOnlySpan<VMValue> arguments, CancellationToken cancellationToken) => VMValue.Undefined;
    }
}
