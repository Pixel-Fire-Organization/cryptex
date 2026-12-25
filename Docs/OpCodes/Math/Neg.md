# Neg

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 71 (`0x47`) |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
neg $A
```

## Description

Changes the sign of the number in `$A`.

### Remarks

- `$A = -[$A]`
- Works for integers and floats. A float keeps its scale.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The number to change |

## Checks

Made in this order each time the instruction runs. A failed check stops the script. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 1 operand | `VM2002` | Built |
| `$A` is MemoryAddress | `VM2003` | Built |
| `$A` holds an integer or a float | `VM2011` | Built |
| The result is within the size limit | `VM2017` | Built |

## Example

```asm
load $0, 5
neg $0           ; -5
```

## Related

[Abs](../Math/Abs.md), [Sub](../Math/Sub.md)
