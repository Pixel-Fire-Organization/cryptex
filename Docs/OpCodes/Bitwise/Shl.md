# Shl

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 36 (`0x24`) |
| Category | [Bitwise](../OpCodes.md) |

## Signature

```asm
shl $A, X
```

## Description

Shifts the integer in `$A` to the left by `X` bits. Stores the result in `$A`.

### Remarks

- `$A = [$A] << X`
- Each step doubles the value.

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
| Result size is within the integer limit | Not assigned | Missing. Integers grow until the host runs out of memory. |

## Current implementation

As of `d52e7f4`:

- **The instruction cannot be used in a loaded script.** The validator expects a slot as the second operand and rejects the correct form; the form it accepts fails at run time with `VM2003`. This is defect A3 in [Design](../../Specs/Design.md). It works only in a script that is run without validation.
- A very large amount, such as 2^31 - 1, makes .NET throw `OverflowException`, which escapes the executor ([G2](../../Specs/ImplementationGaps.md)).

## Example

```asm
load $0, 5
shl $0, 3        ; $0 = 40
```

## Related

[Shr](../Bitwise/Shr.md), [Mul](../Math/Mul.md)
