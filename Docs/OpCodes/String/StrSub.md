# StrSub

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 52 (`0x34`) |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strsub $A, $B, X, Y
```

## Description

Copies the part of the string in `$B` from `X` to `Y` into `$A`.

### Remarks

- The first character has position 0. The character at `Y` is **not** part of the result, so its length is `Y - X`.
- If `X` and `Y` are equal, the result is empty.
- If a position is wrong, `$A` keeps its value.
- A position counts UTF-16 units, so an emoji can be cut in half.
- See [Arrays and strings](../../Specs/ArraysAndStrings.md) for the rules of strings.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the substring |
| `$B` | MemoryAddress | The source string. Not changed. |
| `X` | Constant or MemoryAddress | Start position |
| `Y` | Constant or MemoryAddress | Position after the last character |

## Checks

Made in this order each time the instruction runs. A failed check stops the script, unless the table says that it sets the `Error` flag. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 4 operands | `VM2002` | Built |
| `$A` and `$B` are MemoryAddress, `X` and `Y` are MemoryAddress or Constant | `VM2003` | Built |
| `$B` holds a string | `VM2011` | Built |
| `X` and `Y` are integers | `VM2011` | Built |
| 0 <= `X` <= `Y` <= length | `VM2031`, sets the `Error` flag | Built |
| The result fits in the memory limit. Checked before it is created. | `VM2024` | Built |

## Flags

Sets `Error` when a position is wrong.

## Example

```asm
load $1, "hello world"
strsub $0, $1, 6, 11   ; "world"
```

## Related

[StrChar](../String/StrChar.md), [StrLen](../String/StrLen.md)
