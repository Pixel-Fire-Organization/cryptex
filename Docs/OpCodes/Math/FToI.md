# FToI

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 69 (`0x45`) |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
ftoi $A
```

## Description

Converts the float in `$A` to an integer.

### Remarks

- Cuts the fraction off: 2.7 becomes 2, and -2.7 becomes -2. [`div`](Div.md) cuts in the same direction.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The value to convert |

## Checks

Made in this order each time the instruction runs. A failed check stops the script. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 1 operand | `VM2002` | Built |
| `$A` is MemoryAddress | `VM2003` | Built |
| `$A` holds a float | `VM2011` | Built |

## Example

```asm
load $0, 2.75
ftoi $0          ; 2
```

## Related

[IToF](../Math/IToF.md)
