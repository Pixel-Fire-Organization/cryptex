# Div

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 10 (`0x0A`) |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
div $A, $B
```

## Description

Divides the integer in `$A` by the integer in `$B`. Stores the result in `$A`.

### Remarks

- `$A = [$A] / [$B]`
- The result is truncated toward zero: `-7 / 2` is `-3`, not `-4`.
- The remainder is lost. Use [`mod`](Mod.md) to get it.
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
| `[$B]` is not zero | `VM2015` | Built |

## Example

```asm
load $0, -7
load $1, 2
div $0, $1       ; $0 = -3
```

## Related

[DivF](../Math/DivF.md), [DivImm](../Math/DivImm.md), [Mod](../Math/Mod.md)
