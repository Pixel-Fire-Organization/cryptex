# StrAppend

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 53 (`0x35`) |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strappend $A, $B
```

## Description

Appends the string in `$B` to the end of the string in `$A`.

### Remarks

- `$A = [$A] + [$B]`
- Creates a new string. Other slots that hold the old one keep it.
- See [Arrays and strings](../../Specs/ArraysAndStrings.md) for the rules of strings.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The string to extend |
| `$B` | MemoryAddress | The string to append. Not changed. |

## Checks

Made in this order each time the instruction runs. A failed check stops the script, unless the table says that it sets the `Error` flag. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 2 operands | `VM2002` | Built |
| All operands are MemoryAddress | `VM2003` | Built |
| Both slots hold strings | `VM2011` | Built |
| The result fits in the memory limit. Checked before it is created. | `VM2024` | Built |

## Example

```asm
load $0, "foo"
load $1, "bar"
strappend $0, $1     ; "foobar"
```

## Related

[StrLen](../String/StrLen.md), [NumStr](../String/NumStr.md)
