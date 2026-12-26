using System.Runtime.CompilerServices;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Hooks;

// Runs the script files that it gets, as an application does that uses the package.
var packageVersion = typeof(Executor).Assembly.GetName().Version!;
if ((packageVersion.Major, packageVersion.Minor) != (Executor.VM_VERSION.Major, Executor.VM_VERSION.Minor))
    return Fail($"The package {packageVersion.ToString(3)} contains the VM {Executor.VM_VERSION}. Both must start with the same two numbers.");
if (RuntimeFeature.IsDynamicCodeSupported)
    return Fail("This is no AOT build.");

foreach (var file in args)
{
    var script = ScriptLoader.LoadAndValidate(file, out var problems, new ScriptLoadOptions { AllowDebugScripts = true });
    if (script is null)
        return Fail($"{file}: {string.Join("; ", problems.Errors)}");

    List<string> output = [];
    var executor = new Executor(script) { Console = new ScriptConsole { Output = output.Add } };
    executor.Attach(new HookRegistry().Register(new HealHook()));
    if (!executor.ExecuteScript())
        return Fail($"{file}: {executor.LastError}");
    if (output is not ["100"] || executor.GetExitCode() != 7)
        return Fail($"{file}: The result is {string.Join(", ", output)} and {executor.GetExitCode()}, not 100 and 7.");
    Console.WriteLine($"{file}: ok");
}

return 0;

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}

internal sealed class HealHook() : Hook<long, long>("Player::Heal")
{
    protected override long Execute(long amount, CancellationToken cancellationToken) => 75 + amount;
}
