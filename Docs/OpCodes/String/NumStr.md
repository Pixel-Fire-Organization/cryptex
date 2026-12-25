# NumStr

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 64 (`0x40`) |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
numstr $A, $B
```

## Description

Converts the number in `$B` to a string in `$A`. The reverse of [`strnum`](StrNum.md).

### Remarks

- The text is the one that [`print`](../IntegratedFunctions/Print.md) writes. A float keeps its scale: `1.50`.
- A float with scale 0 has no point in its text, so `strnum` gives an integer for it.
- See [Arrays and strings](../../Specs/ArraysAndStrings.md) for the rules of strings.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the string |
| `$B` | MemoryAddress | The number. Not changed. |

## Checks

Made in this order each time the instruction runs. A failed check stops the script, unless the table says that it sets the `Error` flag. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 2 operands | `VM2002` | Built |
| All operands are MemoryAddress | `VM2003` | Built |
| `$B` holds an integer or a float | `VM2011` | Built |
| The result fits in the memory limit | `VM2024` | Built |

## Example

```asm
load $1, 42
numstr $0, $1    ; "42"
```

## Related

[StrNum](../String/StrNum.md), [Print](../IntegratedFunctions/Print.md)
