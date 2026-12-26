# StrFind

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 67 (`0x43`) |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strfind $A, $B, $C
```

## Description

Stores the position of the string in `$C` inside the string in `$B` in `$A`, or -1 if it does not occur.

### Remarks

- Positions start at 0 and count UTF-16 units.
- Compares character codes. `ss` does not find `ß`.
- An empty string is found at position 0.
- For a `$C` above 64 characters the search needs memory for a moment, 4 bytes for each of its characters. In return its time never grows with the product of both lengths.
- See [Arrays and strings](../../Specs/ArraysAndStrings.md) for the rules of strings.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the position, an integer |
| `$B` | MemoryAddress | The string to search |
| `$C` | MemoryAddress | The string to find |

## Checks

Made in this order each time the instruction runs. A failed check stops the script, unless the table says that it sets the `Error` flag. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 3 operands | `VM2002` | Built |
| All operands are MemoryAddress | `VM2003` | Built |
| `$B` and `$C` hold strings | `VM2011` | Built |
| The table for a long `$C` fits in the memory limit | `VM2024` | Built |

## Example

```asm
load $1, "hello"
load $2, "lo"
strfind $0, $1, $2   ; 3
```

## Related

[StrSub](../String/StrSub.md), [StrLen](../String/StrLen.md)
