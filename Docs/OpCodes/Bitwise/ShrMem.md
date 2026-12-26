# ShrMem

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 63 (`0x3F`) |
| Category | [Bitwise](../OpCodes.md) |

## Signature

```asm
shrmem $A, $B
```

## Description

Shifts the integer in `$A` to the right by the number of bits in `$B`. Stores the result in `$A`.

### Remarks

- `$A = [$A] >> [$B]`
- The sign is kept and the result is rounded down: `-7 >> 1` is `-4`, while [`div`](../Math/Div.md) by 2 gives `-3`.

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

## Example

```asm
load $0, 40
load $1, 3
shrmem $0, $1   ; $0 = 5
```

## Related

[Shr](../Bitwise/Shr.md), [Shl](../Bitwise/Shl.md), [Div](../Math/Div.md)
