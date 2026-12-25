# DivF

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 16 (`0x10`) |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
divf $A, $B
```

## Description

Divides the float in `$A` by the float in `$B`. Stores the result in `$A`.

### Remarks

- `$A = [$A] / [$B]`
- A result that does not end is rounded: `1.0 / 3.0` is `0.3333333333333333333333333333`.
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
| `[$B]` is not zero | `VM2015` | Built |
| Result fits in a float | Not assigned | Missing. .NET throws `OverflowException`, which **escapes the executor** into the host ([G2](../../Specs/ImplementationGaps.md)). |

## Example

```asm
load $0, 10.0
load $1, 4.0
divf $0, $1      ; $0 = 2.5
```

## Related

[Div](../Math/Div.md)
