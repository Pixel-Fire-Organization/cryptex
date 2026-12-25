# StrCmp

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 66 (`0x42`) |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strcmp $A, $B
```

## Description

Compares two strings and sets the `Compare` flag.

### Remarks

- Follow it with a conditional jump, as with [`cmp`](../Logic/Cmp.md).
- Compares the character codes from the start, so the result is the same on every system. Capital letters come before small ones, and `é` comes after `z`.
- If one string is the start of the other, the shorter one is less.
- See [Arrays and strings](../../Specs/ArraysAndStrings.md) for the rules of strings.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Left string |
| `$B` | MemoryAddress | Right string |

## Checks

Made in this order each time the instruction runs. A failed check stops the script, unless the table says that it sets the `Error` flag. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 2 operands | `VM2002` | Built |
| All operands are MemoryAddress | `VM2003` | Built |
| Both slots hold strings | `VM2011` | Built |

## Flags

Sets `Compare`.

## Example

```asm
    load $0, "a"
    load $1, "b"
    strcmp $0, $1
    jeq same
    exit 1
same:
    exit 0
```

## Related

[Cmp](../Logic/Cmp.md), [Jeq](../Logic/Jump/Jeq.md)
