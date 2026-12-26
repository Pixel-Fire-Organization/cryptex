# IToF

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 68 (`0x44`) |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
itof $A
```

## Description

Converts the integer in `$A` to a float.

### Remarks

- Every integer in the range of a float is converted exactly. Nothing is rounded.
- Outside the range `$A` keeps the integer, and the script can react with [`geterror`](../VM/GetError.md) or [`jerr`](../Logic/Jump/JErr.md).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The value to convert |

## Checks

Made in this order each time the instruction runs. A failed check stops the script, unless the table says that it sets the `Error` flag. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 1 operand | `VM2002` | Built |
| `$A` is MemoryAddress | `VM2003` | Built |
| `$A` holds an integer | `VM2011` | Built |
| The integer is from -79,228,162,514,264,337,593,543,950,335 to the same positive number | `VM2040`, sets the `Error` flag | Built |

## Flags

Sets `Error` when the integer is outside the range of a float.

## Example

```asm
load $0, 5
itof $0          ; 5 as a float
```

## Related

[FToI](../Math/FToI.md)
