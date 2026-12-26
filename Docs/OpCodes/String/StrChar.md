# StrChar

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 56 (`0x38`) |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strchar $A, $B, X
```

## Description

Stores the code of the character at position `X` of the string in `$B` in `$A`.

### Remarks

- The result is an integer, as from [`read`](../IntegratedFunctions/Read.md): 97 for `a`. Use [`strsub`](StrSub.md) to get a string.
- If the position is wrong, `$A` keeps its value.
- A position counts UTF-16 units. An emoji consists of two.
- See [Arrays and strings](../../Specs/ArraysAndStrings.md) for the rules of strings.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the character code, an integer |
| `$B` | MemoryAddress | The string. Not changed. |
| `X` | Constant or MemoryAddress | Position |

## Checks

Made in this order each time the instruction runs. A failed check stops the script, unless the table says that it sets the `Error` flag. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 3 operands | `VM2002` | Built |
| `$A` and `$B` are MemoryAddress, `X` is MemoryAddress or Constant | `VM2003` | Built |
| `$B` holds a string | `VM2011` | Built |
| `X` is an integer | `VM2011` | Built |
| `X` is from 0 to length - 1 | `VM2031`, sets the `Error` flag | Built |

## Flags

Sets `Error` when the position is outside the string.

## Example

```asm
load $1, "abc"
strchar $0, $1, 0    ; 97
```

## Related

[StrSub](../String/StrSub.md), [StrLen](../String/StrLen.md)
