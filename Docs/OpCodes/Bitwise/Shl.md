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
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Slot is inside the chunk's region | Not assigned | Missing. Regions are planned. |
| `X` is an index into the constants block | `VM2006` | Built (validator and run time) |
| `[$A]` is filled and both values are integers | `VM2011` | Built |
| `X` is not negative | `VM2019` | Built |
| `X` fits in 32 bits | `VM2012` | Built |
| Result fits in a .NET `BigInteger` | `VM2017` | Built |
| Result size is within the integer limit | Not assigned | Missing. Integers grow until the host runs out of memory. |

## Example

```asm
load $0, 5
shl $0, 3        ; $0 = 40
```

## Related

[ShlMem](../Bitwise/ShlMem.md), [Shr](../Bitwise/Shr.md), [Mul](../Math/Mul.md)
