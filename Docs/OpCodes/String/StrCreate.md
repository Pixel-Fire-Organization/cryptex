# StrCreate

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 51 (`0x33`) |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strcreate $A, X
```

## Description

Creates a string of `X` spaces in `$A`.

### Remarks

- `X` is the length. The string is an ordinary one, and other instructions can make it longer.
- A string with fixed content does not need it: `load $0, "text"`.
- See [Arrays and strings](../../Specs/ArraysAndStrings.md) for the rules of strings.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the string |
| `X` | Constant or MemoryAddress | Length |

## Checks

Made in this order each time the instruction runs. A failed check stops the script, unless the table says that it sets the `Error` flag. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 2 operands | `VM2002` | Built |
| `$A` is MemoryAddress, `X` is MemoryAddress or Constant | `VM2003` | Built |
| `X` is an integer | `VM2011` | Built |
| `X` is not negative | `VM2012` | Built |
| The result fits in the memory limit. Checked before it is created. | `VM2024` | Built |

## Example

```asm
strcreate $0, 16     ; 16 spaces
```

## Related

[StrFree](../String/StrFree.md), [StrAppend](../String/StrAppend.md)
