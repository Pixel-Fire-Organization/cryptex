# Exit

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 2 (`0x02`) |
| Category | [VM control](../OpCodes.md) |

## Signature

```asm
exit X
```

## Description

Stops the script with exit code `X`.

### Remarks

- `X` = 0 means success. Any other value is the script reporting its own failure.
- No instruction after `exit` runs.
- A script that runs past its last instruction also ends normally, with exit code 0.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `X` | Constant | The exit code, an integer |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 1 operand | `VM2002` | Built |
| `X` is Constant | `VM2003` | Built |
| `X` is an index into the constants block | `VM2006` | Built (validator and run time) |
| `X` is an integer | `VM2011` | Built |

## Current implementation

As of `d52e7f4`:

- `ExecuteScript` returns `true` for **every** `exit`, including a non-zero one. The host must also read `GetExitCode()`.
- The exit code is a `BigInteger`, so it can be larger than a process exit code.
- The exit state is never reset: an executor that has run `exit` runs nothing afterwards ([G5](../../Specs/ImplementationGaps.md)).

## Example

```asm
load $0, 1
exit 0           ; the next line never runs
load $0, 2
```

## Related

[Crash](../VM/Crash.md), [Term](../VM/Term.md)
