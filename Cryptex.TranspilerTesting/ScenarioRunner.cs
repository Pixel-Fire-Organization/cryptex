using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Scripts;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Hooks;

namespace Cryptex.TranspilerTesting;

/// <summary>Compiles, saves, loads, validates and runs a source file, and compares the result.</summary>
internal static class ScenarioRunner
{
    internal static IReadOnlyList<string> Run<TFrontEnd>(string sourcePath, string expectedPath) where TFrontEnd : IFrontEnd
    {
        var expected = ExpectedResult.Parse(File.ReadAllText(expectedPath));

        Script compiled;
        try
        {
            compiled = TFrontEnd.Compile(File.ReadAllText(sourcePath));
        }
        catch (Exception ex)
        {
            return [$"It does not compile: {ex.Message}"];
        }

        var script = ScriptLoader.LoadAndValidate(ScriptLoader.Save(compiled), out var validation,
            new ScriptLoadOptions { AllowDebugScripts = true });
        if (script is null)
            return [.. validation.Errors.Select(error => $"It is not valid: {error.Message}")];

        List<string> output = [];
        // An endless loop must not block the tests.
        var executor = new Executor(script, new ExecutorLimits { MaxInstructions = 10_000_000 })
        {
            Console = new ScriptConsole { Output = output.Add }
        };
        var missing = executor.Attach(new HookRegistry().Register(new AddHook()).Register(new AnnounceHook(output)));
        if (missing.Count > 0)
            return [.. missing.Select(problem => $"There is no hook {problem.Declared}.")];
        if (!executor.ExecuteScript())
            return [$"It failed: {executor.LastError}"];

        List<string> differences = [];
        if (!output.SequenceEqual(expected.Output))
            differences.Add($"It printed [{string.Join(" | ", output)}], not [{string.Join(" | ", expected.Output)}].");
        if (executor.GetExitCode() != expected.ExitCode)
            differences.Add($"The exit code is {executor.GetExitCode()}, not {expected.ExitCode}.");
        if (TFrontEnd.NamesVariables)
            differences.AddRange(CompareVariables(script, executor, expected));
        return differences;
    }

    private static IEnumerable<string> CompareVariables(Script script, Executor executor, ExpectedResult expected)
    {
        var slots = script.Chunks[script.EntryPoint].DebugData?.Variables ?? [];
        foreach (var (name, value) in expected.Variables)
        {
            var found = slots.Where(slot => slot.Name == name).Select(slot => executor.GetValueInMemory(slot.Number).ToString()).ToArray();
            if (found is not [var only] || only != value)
                yield return $"The variable {name} is [{string.Join(" | ", found)}], not {value}.";
        }
    }

    private sealed class AddHook() : Hook<long, long, long>("Game::Add")
    {
        protected override long Execute(long argument1, long argument2, CancellationToken cancellationToken) => argument1 + argument2;
    }

    private sealed class AnnounceHook(List<string> output) : Hook<string, NoResult>("Game::Announce")
    {
        protected override NoResult Execute(string argument1, CancellationToken cancellationToken)
        {
            output.Add("announced: " + argument1);
            return default;
        }
    }
}
