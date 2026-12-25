# Console input and output

How scripts print and read. Design sections 6.6 and 11. [Built]

## Host control

A script gets console input and output only if the application enables it. A server or a game usually does not want scripts to read its console.

- `Executor.Console` is the switch. It is `null` by default, which means off.
- It belongs to one executor, so two scripts can write to different places at the same time. Nothing is static.
- `print`, `read` and `readline` check it each time they run. A host may change it during a run.

| `ScriptConsole` member | Used by | If it is missing |
|---|---|---|
| `Output`, a delegate that gets the text | [`print`](../OpCodes/IntegratedFunctions/Print.md) | `print` does nothing |
| `Input`, a `TextReader` | [`read`](../OpCodes/IntegratedFunctions/Read.md), [`readline`](../OpCodes/IntegratedFunctions/ReadLine.md) | The `Error` flag is set with `VM2037`, as at the end of the input |

```csharp
// The console of this process.
var executor = new Executor(script) { Console = ScriptConsole.SystemConsole };

// Or the application's own output and input.
var lines = new List<string>();
executor.Console = new ScriptConsole { Output = lines.Add, Input = new StringReader("first line\nsecond line") };
```

An exception from `Output` or `Input` stops the script with `VM2018` and does not reach the application.

## Input

Reading blocks the thread until input arrives. [Cancelling](Execution.md) a run does not interrupt that. A host that needs it can pass its own `TextReader`, which returns the end of the input.

A script cannot ask whether input is available. It reads, and checks the flag with [`geterror`](../OpCodes/VM/GetError.md).

## Messages of the VM

The VM writes nothing on its own. Runtime errors are in `Executor.LastError`, and problems while loading are in the validation result.
