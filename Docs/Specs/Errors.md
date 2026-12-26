# Errors

What happens when something goes wrong while a script runs. Design section 9.3. The codes are listed in [Error codes](../ErrorCodes.md).

## Two kinds of error

| | Fatal | Recoverable |
|---|---|---|
| Effect | The script stops | The `Error` flag is set, the script continues |
| The script can react | no | yes, with [`geterror`](../OpCodes/VM/GetError.md) |
| Seen by the host | `ExecuteScript` returns `false` | no |
| Today | Everything except invalid input | [`read`](../OpCodes/IntegratedFunctions/Read.md) with invalid input |

[Proposed]: decide for each error which kind it is. Limit violations should be fatal, because a script must not be able to ignore its limits.

The design already implies these:

| Error | Kind |
|---|---|
| Memory, size, budget and depth limits | Fatal [Proposed] |
| `crash`, `term` | Fatal [Built] |
| Invalid input, text that is not a number, position outside a string | Recoverable ([Built] for input) |
| Wrong operands, wrong kinds, division by zero, invalid jump | Fatal today. Whether division by zero should be recoverable is open. |
| A hook that is not declared or gets wrong arguments | Open question |
| An exception inside a hook | A script error [Proposed], kind open |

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

For a fatal error `ExecuteScript` returns `false`, the exit code is -1, and one line goes to `PrintingDelegates.WriteError`:

```
Execution of script threw a runtime exception: Runtime exception: 2015 | Division by zero attempted.
```

**No exception may escape the executor** [Proposed]. An application must be able to run any script without wrapping the call in `try`. An unexpected .NET exception becomes the script error `VM2018`. What can still escape is an exception from a replaced `PrintingDelegates.WriteError`. See [Implementation gaps](ImplementationGaps.md).

## Exceptions in the code

| Type | Visibility | Use |
|---|---|---|
| `VMRuntimeException` | internal | Carries a runtime error up to the executor |
| `TerminateInstructionFoundException` | internal | Raised by `term` |
| `InvalidDataType` | internal | Not used |
| `RequiredMessageNotFoundException` | public | Not used |

`VMRuntimeException` is internal, but public methods throw it to callers outside the VM: `VMValue.AsInteger`, `ConstantsBlock.Get` and `ExecutorMemory.SetSlot`, for example. A host can catch it only as `Exception` ([G9](ImplementationGaps.md)).

## Open questions

- How does the host learn the error code, the chunk and the instruction? Today it gets only text, and the text does not name the instruction.
- Should the host see that the `Error` flag was still set at the end?
