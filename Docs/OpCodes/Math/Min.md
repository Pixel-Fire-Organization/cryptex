# Min

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 73 (`0x49`) |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
min $A, $B
```

## Description

Keeps the smaller of the two numbers in `$A`.

### Remarks

- Works for two integers or two floats.
- If both are equal, `$A` does not change.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | First number and destination |
| `$B` | MemoryAddress | Second number. Not changed. |

## Checks

Made in this order each time the instruction runs. A failed check stops the script. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 2 operands | `VM2002` | Built |
| Both operands are MemoryAddress | `VM2003` | Built |
| Both slots hold integers, or both hold floats | `VM2011` | Built |

## Example

```asm
load $0, 5
load $1, 3
min $0, $1       ; 3
```

## Related

[Max](../Math/Max.md), [Cmp](../Logic/Cmp.md)
