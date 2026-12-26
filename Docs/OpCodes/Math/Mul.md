# Mul

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 9 (`0x09`) |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
mul $A, $B
```

## Description

Multiplies two integers. Stores the result in `$A`.

### Remarks

- `$A = [$A] * [$B]`
- Integers are unbounded; see [Values](../../Specs/Values.md).
- `$A` and `$B` may be the same slot.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Left operand and destination, an integer |
| `$B` | MemoryAddress | Right operand, an integer. Not changed. |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 2 operands | `VM2002` | Built |
| Both operands are MemoryAddress | `VM2003` | Built |
| Slots are in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Slots are inside the chunk's region | Not assigned | Missing. Regions are planned. |
| `[$A]` and `[$B]` are filled and are integers | `VM2011` | Built |
| Result fits in a .NET `BigInteger` | `VM2017` | Built |
| Result size is within the integer limit | Not assigned | Missing. Integers grow until the host runs out of memory. |

## Example

```asm
load $0, 5
load $1, 3
mul $0, $1       ; $0 = 15
```

## Related

[MulF](../Math/MulF.md), [MulImm](../Math/MulImm.md)
