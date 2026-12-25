# Errors

What happens when something goes wrong while a script runs. Design section 9.3. The codes are listed in [Error codes](../ErrorCodes.md).

## Two kinds of error

| | Fatal | Recoverable |
|---|---|---|
| Effect | The script stops | The `Error` flag is set, the script continues |
| The script can react | no | yes, with [`geterror`](../OpCodes/VM/GetError.md) |
| Seen by the host | `ExecuteScript` returns `false`, and `LastError` has the details | `PendingError`, if the script never read the flag |
| Raised today | Everything except invalid input | [`read`](../OpCodes/IntegratedFunctions/Read.md) with invalid input |

The table in [Error codes](../ErrorCodes.md) gives the kind of each code. The rule: an error is recoverable only if the **data** may be wrong although the script is right.

| Error | Kind |
|---|---|
| Invalid input, text that is not a number, position outside a string | Recoverable |
| Memory, size, budget and depth limits, cancellation | Fatal. A script must not be able to ignore its limits. |
| Wrong operands, wrong kinds, division by zero, array index, invalid jump | Fatal |
| A hook that is unknown, gets wrong arguments or throws an exception | Fatal |
| `crash`, `term` | Fatal, whichever code `crash` names |

## Recovering

An instruction that sets the flag does not change its destination. The script asks for the error directly after the instruction:

```asm
    read $0
    geterror $1
    load $2, 0
    cmp $1, $2
    jeq valid
    load $0, -1          ; use a default value
valid:
    print $0
```

`jerr` will shorten this [Planned].

## What the host sees

For a fatal error `ExecuteScript` returns `false` and the exit code is -1. `Executor.LastError` holds the code, the message, the chunk, the instruction and, in a debug script, the place in the source. One line also goes to `PrintingDelegates.WriteError`:

```
Execution of script threw a runtime exception: 2015 | Division by zero attempted. In chunk 'main' at instruction 2. Source: line 2, column 3.
```

**No exception escapes the executor** [Built]. An application can run any script without wrapping the call in `try`. An unexpected .NET exception becomes the script error `VM2018`, with the exception in `LastError.Cause`. An exception from a replaced `PrintingDelegates.WriteError` is dropped, because the error is in `LastError` anyway.

```csharp
if (!executor.ExecuteScript())
    Console.Error.WriteLine($"{executor.LastError!.Code} at instruction {executor.LastError.InstructionIndex}");
```

## Exceptions in the code

| Type | Visibility | Use |
|---|---|---|
| `VMRuntimeException` | public | Carries a runtime error up to the executor. Has the `Code`. |
| `TerminateInstructionFoundException` | internal | Raised by `term` |

The executor catches both. A host sees `VMRuntimeException` only if it calls a method such as `VMValue.AsInteger`, `ConstantsBlock.Get` or `ExecutorMemory.SetSlot` itself.
