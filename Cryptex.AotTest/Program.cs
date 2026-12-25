using System.Runtime.CompilerServices;
using Cryptex;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;
using Cryptex.VM.Execution.Scripts.Loaders;
using JavaScriptTranspiler.Compilation;

// Run as a Native AOT build by CI. The tests on the normal runtime do not find what is missing in such a build.

List<string> output = [];
PrintingDelegates.WriteMessage = output.Add;

var failures = 0;

Check("this is an AOT build", !RuntimeFeature.IsDynamicCodeSupported);

Check("save, load, validate and run", Run(BuildScript()) is (3, ["42"]));

Check("constants of every kind are saved", Run(BuildScriptWithConstants()) is (0, ["1.50", "text"]));
Check("a damaged file is refused", RefusesDamagedFile());

// One line for each front end.
Check("JavaScript", Run(ScriptCompiler.Compile(
    """
    let sum = 0;
    for (let i = 1; i <= 4; i++) { if (i != 2) sum += i << 1; }
    console.log(sum);
    console.log(1.5 * 3);
    console.log('done');
    return 7;
    """)) is (7, ["16", "4.5", "done"]));
Check("JavaScript error with a position", RefusesJavaScript("let a = 1;\n  a?.b;", 2, 3));

Console.WriteLine(failures == 0 ? "All checks passed." : $"{failures} check(s) failed.");
return failures == 0 ? 0 : 1;

void Check(string name, bool passed)
{
    Console.WriteLine($"{(passed ? "ok    " : "FAILED")} {name}");
    if (!passed)
        failures++;
}

(int ExitCode, List<string> Output) Run(Script script)
{
    output.Clear();
    var loaded = ScriptLoader.LoadAndValidate(ScriptLoader.Save(script), out var result);
    if (loaded is null)
    {
        Console.WriteLine(string.Join(Environment.NewLine, result.Errors.Select(e => e.Message)));
        return (-1, []);
    }

    var executor = new Executor(loaded);
    return executor.ExecuteScript() ? ((int)executor.GetExitCode(), output) : (-1, output);
}

static bool RefusesDamagedFile()
{
    PrintingDelegates.WriteException = _ => { };
    var data = ScriptLoader.Save(BuildScript());
    return ScriptLoader.LoadAndValidate(data[..^1], out var result) is null && !result.IsValid;
}

static bool RefusesJavaScript(string source, int line, int column)
{
    try
    {
        ScriptCompiler.Compile(source);
        return false;
    }
    catch (ScriptCompileException ex)
    {
        return (ex.Line, ex.Column) == (line, column);
    }
}

static Script BuildScript() => new("aot",
    [
        new ScriptChunk("main",
        [
            new ScriptInstruction(OpCodes.Load, [Slot(0), Constant(0)]),
            new ScriptInstruction(OpCodes.AddImm, [Slot(0), Constant(1)]),
            new ScriptInstruction(OpCodes.Print, [Slot(0)]),
            new ScriptInstruction(OpCodes.Exit, [Constant(1)])
        ])
    ],
    [VMValue.FromInteger(39), VMValue.FromInteger(3)]);

static Script BuildScriptWithConstants() => new("constants",
    [
        new ScriptChunk("main",
        [
            new ScriptInstruction(OpCodes.Load, [Slot(0), Constant(0)]),
            new ScriptInstruction(OpCodes.Print, [Slot(0)]),
            new ScriptInstruction(OpCodes.Load, [Slot(1), Constant(1)]),
            new ScriptInstruction(OpCodes.Print, [Slot(1)])
        ])
    ],
    [VMValue.FromFloat(1.50m), VMValue.FromString("text")]);

static ScriptInstructionArgument Slot(int slot) => new(slot, InstructionArgumentType.MemoryAddress);

static ScriptInstructionArgument Constant(int index) => new(index, InstructionArgumentType.Constant);
