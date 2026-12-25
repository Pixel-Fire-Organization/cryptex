# SubF

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 13 (`0x0D`) |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
subf $A, $B
```

## Description

Subtracts the float in `$B` from the float in `$A`. Stores the result in `$A`.

### Remarks

- `$A = [$A] - [$B]`
- Floats are .NET `decimal`: exact decimal fractions with 28 to 29 significant digits. The scale is kept, so `1.50 + 2.50` is `4.00`.
- `$A` and `$B` may be the same slot.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Left operand and destination, a float |
| `$B` | MemoryAddress | Right operand, a float. Not changed. |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 2 operands | `VM2002` | Built |
| Both operands are MemoryAddress | `VM2003` | Built |
| Slots are in range and inside the chunk's region | Not assigned | Missing. A negative slot reads as empty and fails the next check; there is no upper bound. |
| `[$A]` and `[$B]` are filled and are floats | `VM2011` | Built |
| Result fits in a float | Not assigned | Missing. .NET throws `OverflowException`, which **escapes the executor** into the host ([G2](../../Specs/ImplementationGaps.md)). |

## Example

```asm
load $0, 5.5
load $1, 2.0
subf $0, $1      ; $0 = 3.5
```

## Related

[Sub](../Math/Sub.md), [DecF](../Math/DecF.md)
