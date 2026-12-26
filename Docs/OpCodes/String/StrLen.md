# StrLen

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 65 (`0x41`) |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strlen $A, $B
```

## Description

Stores the length of the string in `$B` in `$A`.

### Remarks

- Counts UTF-16 units, as `strchar` and `strsub` do. An emoji has the length 2.
- See [Arrays and strings](../../Specs/ArraysAndStrings.md) for the rules of strings.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the length, an integer |
| `$B` | MemoryAddress | The string. Not changed. |

## Checks

Made in this order each time the instruction runs. A failed check stops the script, unless the table says that it sets the `Error` flag. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 2 operands | `VM2002` | Built |
| All operands are MemoryAddress | `VM2003` | Built |
| `$B` holds a string | `VM2011` | Built |

## Example

```asm
load $1, "abc"
strlen $0, $1    ; 3
```

## Related

[StrChar](../String/StrChar.md), [StrSub](../String/StrSub.md)
