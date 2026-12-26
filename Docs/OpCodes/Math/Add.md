# Add

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 6 (`0x06`) |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
add $A, $B
```

## Description

Adds two integers. Stores the result in `$A`.

### Remarks

- `$A = [$A] + [$B]`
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
| Result size is within the integer limit | Not assigned | Missing. Integers grow until the host runs out of memory. |

## Example

```asm
load $0, 5
load $1, 3
add $0, $1       ; $0 = 8
```

## Related

[AddF](../Math/AddF.md), [AddImm](../Math/AddImm.md), [Inc](../Math/Inc.md)
