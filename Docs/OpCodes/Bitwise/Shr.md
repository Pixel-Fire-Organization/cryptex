# Shr

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 37 (`0x25`) |
| Category | [Bitwise](../OpCodes.md) |

## Signature

```asm
shr $A, X
```

## Description

Shifts the integer in `$A` to the right by `X` bits. Stores the result in `$A`.

### Remarks

- `$A = [$A] >> X`
- The sign is kept and the result is rounded down: `-7 >> 1` is `-4`, while [`div`](../Math/Div.md) by 2 gives `-3`.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The integer to shift, and the destination |
| `X` | Constant | Number of bits, an integer that is not negative |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 2 operands | `VM2002` | Built |
| `$A` is MemoryAddress, `X` is Constant | `VM2003` | Built |
| Slot is in range and inside the chunk's region | Not assigned | Missing. A negative slot reads as empty and fails the next check; there is no upper bound. |
| `X` is an index into the constants block | `VM2006` | Built (validator and run time) |
| `[$A]` is filled and both values are integers | `VM2011` | Built |
| `X` fits in 32 bits | `VM2012` | Built |
| `X` is not negative | Not assigned | Missing. A negative amount shifts the other way. |

## Current implementation

As of `d52e7f4`:

- **The instruction cannot be used in a loaded script.** The validator expects a slot as the second operand and rejects the correct form; the form it accepts fails at run time with `VM2003`. This is defect A3 in [Design](../../Specs/Design.md). It works only in a script that is run without validation.

## Example

```asm
load $0, 40
shr $0, 3        ; $0 = 5
```

## Related

[Shl](../Bitwise/Shl.md), [Div](../Math/Div.md)
