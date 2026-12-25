# Crash

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 3 (`0x03`) |
| Category | [VM control](../OpCodes.md) |

## Signature

```asm
crash X
```

## Description

Stops the script with error code `X`.

### Remarks

- `X` must be a known [error code](../../ErrorCodes.md), for example 2015.
- `crash` is fatal. It does not set the `Error` flag, so [`geterror`](GetError.md) cannot recover from it.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `X` | Constant | A known error code, an integer |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 1 operand | `VM2002` | Built |
| `X` is Constant | `VM2003` | Built |
| `X` is an index into the constants block | `VM2006` | Built (validator and run time) |
| `X` is an integer | `VM2011` | Built |
| `X` fits in 32 bits | `VM2012` | Built |
| `X` is a known error code | `VM2003` | Built |

## Current implementation

As of `d52e7f4`:

- Every valid `crash` ends the same way for the host: `ExecuteScript` returns `false` and the exit code is -1. The chosen code appears only in the text passed to `PrintingDelegates.WriteError` ([G6](../../Specs/ImplementationGaps.md)).
- `crash 0` is accepted, because 0 is the code `SYS0000`.

## Example

```asm
crash 2015       ; reports "Division by zero attempted."
```

## Open questions

- How should a host read the error code without parsing text?

## Related

[Exit](../VM/Exit.md), [GetError](../VM/GetError.md)
