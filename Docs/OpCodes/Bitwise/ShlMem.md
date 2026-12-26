# ShlMem

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 62 (`0x3E`) |
| Category | [Bitwise](../OpCodes.md) |

## Signature

```asm
shlmem $A, $B
```

## Description

Shifts the integer in `$A` to the left by the number of bits in `$B`. Stores the result in `$A`.

### Remarks

- `$A = [$A] << [$B]`
- Each step doubles the value.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The integer to shift, and the destination |
| `$B` | MemoryAddress | Number of bits, an integer that is not negative. Not changed. |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 2 operands | `VM2002` | Built |
| Both operands are MemoryAddress | `VM2003` | Built |
| Slots are in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Slots are inside the chunk's region | Not assigned | Missing. Regions are planned. |
| `[$A]` and `[$B]` are filled and are integers | `VM2011` | Built |
| `[$B]` is not negative | `VM2019` | Built |
| `[$B]` fits in 32 bits | `VM2012` | Built |
| Result fits in a .NET `BigInteger` | `VM2017` | Built |
| Result size is within the integer limit | Not assigned | Missing. Integers grow until the host runs out of memory. |

## Example

```asm
load $0, 5
load $1, 3
shlmem $0, $1   ; $0 = 40
```

## Related

[Shl](../Bitwise/Shl.md), [Shr](../Bitwise/Shr.md), [Mul](../Math/Mul.md)
