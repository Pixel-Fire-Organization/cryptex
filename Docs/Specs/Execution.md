# Execution

How the executor runs a script, and the rules every instruction follows. Design sections 4, 6 and 9.2.

## The executor [Built]

One `Executor` runs one script. It owns the [memory](Memory.md), the [flags](../VM/VM%20Flags.md) and the exit code.

| Member | Behaviour |
|---|---|
| `new Executor(script, limits)` | Creates empty memory and cleared flags. Runs nothing. `limits` is optional, see [Sandbox](Sandbox.md). |
| `ExecuteScript(token)` | Runs the script from its entry point. The token is optional. Clears the slots, the flags, the exit code and `LastError` of an earlier run first. |
| `ExecuteChunk(name = "main", token)` | Runs the chunk with that name in the same way. Chunks of release scripts have no names. |
| `ExecuteChunk(index, token)` | Runs one chunk in the same way |
| `Attach(hooks)` | Connects the hooks that the script declares, and returns what is missing. See [Hooks](Hooks.md). |
| `Console` | Where the script prints and reads. Off by default. See [Console input and output](ConsoleIO.md). |
| `LastError` | Why the last run failed: code, message, chunk, instruction, source position and, for `VM2018`, the .NET exception. `null` if it did not fail. |
| `PendingError` | An error that set the `Error` flag and that the script never read, or `null` |
| `GetExitCode()` | The exit code, a `BigInteger` |
| `UsedMemory` | The bytes counted against `ExecutorLimits.MaxMemory` |
| `GetValueInMemory(slot)` | One slot, `Undefined` if it is empty. After a run that ended inside a call these are the slots of the called chunk. |
| `DumpMemory()` | All filled slots of the same chunk as text |
| `VM_VERSION` | The version of this VM, 0.1. See [Versions](../VM/Versions.md). |

### Results of `ExecuteScript` and `ExecuteChunk`

| How the script ended | Return value | Exit code |
|---|:---:|---|
| `ret` in the chunk where the run started | `true` | 0 |
| `exit X` | `true` | `X` |
| Runtime error or `crash` | `false` | -1 |
| `term` | `false` | -2 |
| The script is not validated or has an incompatible version, its hooks are not attached, or the chunk does not exist | `false` | -1. Nothing ran. |

`false` means that a runtime error was thrown, and `LastError` says which. `true` means that there was none, not that the script reports success: `exit 1` also gives `true`.

The executor runs only scripts that passed the [validator](Validation.md). Others fail with `VM2022`. Changing the version, the entry point, the hooks or the chunks of a script means that it has to be validated again. The executor does not notice changes inside a chunk.

No exception escapes a run, not even one from the application's own console or hooks. Starting an executor that is already running is a mistake of the host and throws an `InvalidOperationException`. [Built]

## The run loop [Built]

```mermaid
flowchart TD
    A["Next instruction = 0"] --> B{"Script finished?"}
    B -- "yes" --> Z["Run ends"]
    B -- "no" --> R{"Inside the chunk?"}
    R -- "no" --> V["Error 2038"]
    R -- "yes" --> L["Check cancellation and budget"]
    L --> C["Look up the opcode"]
    C -- "not built" --> X["Error 2008"]
    C --> S["Check slot numbers"]
    S -- "check fails" --> Y
    S --> D["Run the instruction"]
    D -- "check fails" --> Y["Script error"]
    D --> B
```

The next instruction is the following one, unless the instruction chooses another: a jump inside the chunk, or `call` and `ret` in another chunk. The executor checks the target. One loop runs all chunks, see [Functions](Functions.md). An instruction that fails leaves the changes of earlier instructions in place; there is no rollback.

## Checks in every instruction [Planned, partly built]

Each instruction checks its inputs in this order before it changes anything:

| Step | Check | State today |
|---:|---|---|
| 1 | Operand count and types | [Built] |
| 2 | Slots in range | [Built]: the run loop checks all slot operands before it runs the instruction, so before step 1. |
| 3 | Kinds of the values | [Built] |
| 4 | Limits of the values: zero, index, shift, size | [Built] for the instructions that exist |
| 5 | Memory limit and instruction budget | [Built]. The loop checks the budget before step 1. |
| 6 | Execute | |

A failed check is a script error, not a .NET exception that reaches the host. [Built]

## Limits on running [Built]

Before each instruction the loop checks two things. Both stop the script with a fatal error, and each has its own code, so the host can tell them apart.

- **Instruction budget:** a run may execute `ExecutorLimits.MaxInstructions`. The default is the largest `long`, so in practice there is no limit until the host sets one. Error `VM2025`.
- **Cancellation:** `ExecuteScript` and `ExecuteChunk` take a `CancellationToken`. Error `VM2026`.

All `nop` instructions of a run together may wait for `ExecutorLimits.MaxWaitTime`, by default one minute. One that would pass the limit fails at once with `VM2036`. Cancelling ends a wait early.

Cancelling cannot interrupt a script that waits for console input. It stops when the input arrives.

```csharp
using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
bool finished = executor.ExecuteScript(timeout.Token);
```

## Adding an instruction

Steps 1, 4, 5 and 8 follow the contributor rules in `.github`. Steps 2, 3 and 6 follow the design. Step 7 is [Suggested].

1. Check that existing instructions cannot do the job. The set stays small on purpose.
2. Add it to [Design](Design.md) first. It is the place where core ideas change.
3. Add the opcode at the **end** of the list of real opcodes, so that no number changes.
4. Write a class that implements `IInstruction`, one class per opcode. It must not hold state, because all executors share one object.
5. Add it to the table in `OpCodeInfo.Create`, with operand types that match the class.
6. Test the normal case and **each failing check**. An instruction without those tests is not complete.
7. Add a benchmark.
8. Add a reference page and a row in [OpCodes](../OpCodes/OpCodes.md).

Rules for the `Execute` method: check first, change last. No reflection or generated code, because of [AOT](Distribution.md). No memory allocation of its own beyond the result.
