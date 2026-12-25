# StrFree

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 54 (`0x36`) |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strfree $A
```

## Description

Empties `$A`, which must hold a string.

### Remarks

- Works like [`free`](../Memory/Free.md), but refuses everything except a string.
- See [Arrays and strings](../../Specs/ArraysAndStrings.md) for the rules of strings.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The string to delete |

## Checks

Made in this order each time the instruction runs. A failed check stops the script, unless the table says that it sets the `Error` flag. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 1 operand | `VM2002` | Built |
| The operand is MemoryAddress | `VM2003` | Built |
| `$A` holds a string | `VM2011` | Built |

## Example

```asm
strfree $0
```

## Related

[StrCreate](../String/StrCreate.md), [Free](../Memory/Free.md)
