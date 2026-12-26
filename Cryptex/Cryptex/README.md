# Cryptex

A virtual machine for scripts in .NET applications. A script can only do what the application offers, and has limits for
time and memory. Works with Native AOT.

The packages are in GitHub Packages, not on nuget.org. [Add that feed](https://github.com/Pixel-Fire-Organization/cryptex/blob/master/Docs/Specs/Distribution.md) first.

Scripts are compiled from C#, JavaScript, Lua, Python or text assembly with the tool `Cryptex.Cli`:

```bash
dotnet tool install Cryptex.Cli
dotnet cryptex compile game.js
```

This gives `game.crx`, which the application loads and runs. For the JavaScript

```js
// hook Player::Heal(int) -> int
console.log(Player.Heal(25));
return 7;
```

the application offers the hook `Player::Heal`:

```csharp
using System.Numerics;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Hooks;

var options = new ScriptLoadOptions { AllowDebugScripts = true };
var script = ScriptLoader.LoadAndValidate("game.crx", out var problems, options)
             ?? throw new InvalidOperationException(string.Join("\n", problems.Errors));

var executor = new Executor(script) { Console = ScriptConsole.SystemConsole };
executor.Attach(new HookRegistry().Register(new HealHook()));

if (executor.ExecuteScript())
    Console.WriteLine($"The script returned {executor.GetExitCode()}.");
else
    Console.WriteLine(executor.LastError);

internal sealed class HealHook() : Hook<long, long>("Player::Heal")
{
    protected override long Execute(long amount, CancellationToken cancellationToken) => 75 + amount;
}
```

Scripts are debug scripts unless `compile` gets a private key. An application should only allow signed ones in production,
see [Builds](https://github.com/Pixel-Fire-Organization/cryptex/blob/master/Docs/Specs/Builds.md).

The version of the package starts with the version of the virtual machine. A script
runs only with the same major version, and with the same or a newer minor version.

[Documentation](https://github.com/Pixel-Fire-Organization/cryptex/blob/master/Docs/README.md)
