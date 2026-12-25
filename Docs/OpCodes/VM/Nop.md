# Nop

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 1 (`0x01`) |
| Category | [VM control](../OpCodes.md) |

## Signature

```asm
nop X
```

## Description

Waits for `X` milliseconds and does nothing else.

### Remarks

- `X` is in the range 0 to 2^31 - 1 (2,147,483,647, about 24.8 days).
- `nop 0` returns at once.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `X` | Constant | Milliseconds to wait, an integer |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 1 operand | `VM2002` | Built |
| `X` is Constant | `VM2003` | Built |
| `X` is an index into the constants block | `VM2006` | Built (validator and run time) |
| `X` is an integer | `VM2011` | Built |
| `X` is from 0 to 2^31 - 1 | `VM2012` | Built |
| The wait is within the script's time limit | Not assigned | Missing. The cap is [Proposed]; see [Sandbox](../../Specs/Sandbox.md). |

## Current implementation

As of `d52e7f4`:

- Uses `Thread.Sleep`, so the host thread is blocked for the whole wait and cannot cancel it.

## Example

```asm
nop 1
```

## Related

[Exit](../VM/Exit.md)
