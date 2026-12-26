using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Cryptex.VM.Assembler;
using Cryptex.VM.Composition;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Execution.Scripts.Validation;
using Cryptex.VM.Hooks;
using JavaScriptTranspiler.Compilation;

// Run as a Native AOT build by CI. The tests on the normal runtime do not find what is missing in such a build.

var allowDebug = new ScriptLoadOptions { AllowDebugScripts = true };
List<string> output = [];

var failures = 0;

Check("this is an AOT build", !RuntimeFeature.IsDynamicCodeSupported);

Check("save, load, validate and run", Run(BuildScript()) is (3, ["42"]));

Check("constants of every kind are saved", Run(BuildScriptWithConstants()) is (0, ["1.50", "text"]));
Check("a damaged file is refused", RefusesDamagedFile());
Check("a release file is signed and verified", VerifiesSignatures());
Check("a script calls a hook", CallsHook());
Check("text assembly is assembled, run and printed", Assembles());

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
    var loaded = ScriptLoader.LoadAndValidate(ScriptLoader.Save(script), out var result, allowDebug);
    if (loaded is null)
    {
        Console.WriteLine(string.Join(Environment.NewLine, result.Errors.Select(e => e.Message)));
        return (-1, []);
    }

    var executor = new Executor(loaded) { Console = new ScriptConsole { Output = output.Add } };
    return executor.ExecuteScript() ? ((int)executor.GetExitCode(), output) : (-1, output);
}

bool RefusesDamagedFile()
{
    var data = ScriptLoader.Save(BuildScript());
    return ScriptLoader.Load(data, allowDebug) is not null
           && ScriptLoader.LoadAndValidate(data[..^1], out var result, allowDebug) is null && !result.IsValid;
}

static bool VerifiesSignatures()
{
    using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    var data = ScriptLoader.SaveRelease(BuildScript(), key);
    var options = new ScriptLoadOptions { PublicKeys = [ScriptPublicKey.Import(key.ExportSubjectPublicKeyInfo())] };
    var accepted = ScriptLoader.Load(data, options) is not null;

    data[^1] ^= 1;
    return accepted && ScriptLoader.Load(data, options) is null;
}

static bool Assembles()
{
    const string SOURCE = ".chunk main\n    load $0, 5\n    load $1, \"a\"\n    strlen $1, $1\n    add $0, $1\n    ret\n";
    if (!ScriptAssembler.TryAssemble(SOURCE, out var script, out _))
        return false;

    var executor = new Executor(script);
    return executor.ExecuteScript()
           && executor.GetValueInMemory(0) == VMValue.FromInteger(6)
           && ScriptDisassembler.Disassemble(script) == SOURCE;
}

static bool CallsHook()
{
    var composer = ScriptComposer.Create("hook");
    var hook = composer.DeclareHook("Test::Repeat(string, int) -> string");
    var text = composer.AddConstant(VMValue.FromString("ab"));
    var count = composer.AddConstant(VMValue.FromInteger(3));
    var script = composer.AddChunk("main", c => c
        .Emit(OpCodes.Load, Slot(0), Constant(text))
        .Emit(OpCodes.Load, Slot(1), Constant(count))
        .Emit(OpCodes.Arg, Slot(0))
        .Emit(OpCodes.Arg, Slot(1))
        .EmitExec(2, hook)
        .Emit(OpCodes.Ret)).Build();

    var executor = new Executor(script);
    return ScriptValidator.Validate(script).IsValid
           && executor.Attach(new HookRegistry().Register(new RepeatHook())).Count == 0
           && executor.ExecuteScript()
           && executor.GetValueInMemory(2) == VMValue.FromString("ababab");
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
            new ScriptInstruction(OpCodes.Exit, [Constant(1)]),
            new ScriptInstruction(OpCodes.Ret)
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
            new ScriptInstruction(OpCodes.Print, [Slot(1)]),
            new ScriptInstruction(OpCodes.Ret)
        ])
    ],
    [VMValue.FromFloat(1.50m), VMValue.FromString("text")]);

static ScriptInstructionArgument Slot(int slot) => new(slot, InstructionArgumentType.MemoryAddress);

static ScriptInstructionArgument Constant(int index) => new(index, InstructionArgumentType.Constant);

internal sealed class RepeatHook() : Hook<string, int, string>("Test::Repeat")
{
    protected override string Execute(string text, int count, CancellationToken cancellationToken)
        => string.Concat(Enumerable.Repeat(text, count));
}
