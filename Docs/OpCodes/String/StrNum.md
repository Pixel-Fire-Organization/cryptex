# StrNum

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 55 (`0x37`) |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strnum $A, $B
```

## Description

Parses the string in `$B` as a number and stores it in `$A`.

### Remarks

- A number is an optional `+` or `-`, digits, and optionally a point with more digits.
- With a point the result is a float, otherwise an integer.
- Not accepted: spaces, `.5`, `5.`, `1e3`, `1,000`, and digits of other scripts.
- A float above the [range](../../Specs/Values.md) is not accepted either. Digits beyond the precision of a float are rounded.
- If the text is not a number, `$A` keeps its value, and the script can react with [`geterror`](../VM/GetError.md).
- See [Arrays and strings](../../Specs/ArraysAndStrings.md) for the rules of strings.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the number |
| `$B` | MemoryAddress | The string. Not changed. |

## Checks

Made in this order each time the instruction runs. A failed check stops the script, unless the table says that it sets the `Error` flag. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 2 operands | `VM2002` | Built |
| All operands are MemoryAddress | `VM2003` | Built |
| `$B` holds a string | `VM2011` | Built |
| The text is a number | `VM2032`, sets the `Error` flag | Built |
| The integer is within the limit of the host | `VM2017` | Built |

## Flags

Sets `Error` when the text is not a number.

## Example

```asm
load $1, "42"
strnum $0, $1
```

## Related

[NumStr](../String/NumStr.md), [GetError](../VM/GetError.md)
