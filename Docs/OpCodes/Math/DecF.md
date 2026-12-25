# DecF

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 14 (`0x0E`) |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
decf $A
```

## Description

Subtracts 1 from the float in `$A`.

### Remarks

- `$A = [$A] - 1`
- Floats are .NET `decimal`: exact decimal fractions with 28 to 29 significant digits. The scale is kept, so `1.50 + 2.50` is `4.00`.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The slot to change, a float |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 1 operand | `VM2002` | Built |
| `$A` is MemoryAddress | `VM2003` | Built |
| Slot is in range and inside the chunk's region | Not assigned | Missing. A negative slot reads as empty and fails the next check; there is no upper bound. |
| `[$A]` is filled and is a float | `VM2011` | Built |
| Result fits in a float | Not assigned | Missing. .NET throws `OverflowException`, which **escapes the executor** into the host ([G2](../../Specs/ImplementationGaps.md)). |

## Example

```asm
load $0, 1.5
decf $0          ; $0 = 0.5
```

## Related

[Dec](../Math/Dec.md), [SubF](../Math/SubF.md)
