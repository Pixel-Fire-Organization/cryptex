# Console input and output

How scripts print and read, and where the VM's own messages go. Design sections 6.6 and 11.

## Output [Built]

All text leaves the VM through four delegates in `PrintingDelegates`. The host can replace each.

| Delegate | Receives | Default |
|---|---|---|
| `WriteMessage` | The text of [`print`](../OpCodes/IntegratedFunctions/Print.md) | Blue console line starting with `[MSG]` |
| `WriteWarning` | The compatibility warning | Yellow, `[WRN]` |
| `WriteError` | Runtime errors | Red, `[ERR]` |
| `WriteException` | Exceptions while loading | Red, `[EXC]` |

```csharp
var lines = new List<string>();
PrintingDelegates.WriteMessage = lines.Add;
```

A replacement must not throw. Its exception would pass through the executor to the host.

## Input [Built]

[`read`](../OpCodes/IntegratedFunctions/Read.md) and [`readline`](../OpCodes/IntegratedFunctions/ReadLine.md) read from `Console`. There is no delegate for input. A host can only redirect it for the whole process with `Console.SetIn`. Reading blocks the thread until input arrives.

## Host control [Proposed]

A script gets console input and output only if the application enables it. A server or a game usually does not want scripts to read its console.

- It is off by default. The design says "only if the app enables it".
- `print`, `read` and `readline` check it each time they run.
- [Suggested]: the switch belongs to one executor.

### Open questions

- What does `print` do when output is off: nothing, or an error?
- Can a script ask whether input is available?

## Current implementation

As of `d52e7f4`:

- The delegates are static, so all executors in a process share them. Two scripts cannot write to different places, and a test that replaces a delegate affects others that run at the same time. The design moves hook registration away from static state for the same reason.
- Input and output are always on.
- `read` parses a whole line, unlike the design ([G1](ImplementationGaps.md)).
