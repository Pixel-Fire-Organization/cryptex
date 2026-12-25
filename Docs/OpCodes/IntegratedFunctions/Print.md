# Print

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 57 (`0x39`) |
| Category | [Integrated functions](../OpCodes.md) |

## Signature

```asm
print $A
```

## Description

Writes the value in `$A` as text.

### Remarks

- Integers are written as decimal digits, floats keep their scale (`1.50`), strings are written as they are.
- The text always uses a dot as the decimal separator, whatever the system's language.
- Console access is meant to be off unless the host enables it [Proposed]. See [Console input and output](../../Specs/ConsoleIO.md).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The value to write. Not changed. |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 1 operand | `VM2002` | Built |
| `$A` is MemoryAddress | `VM2003` | Built |
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Slot is inside the chunk's region | Not assigned | Missing. Regions are planned. |
| `$A` is filled | `VM2007` | Built |
| The host enabled output | Not assigned | Missing. Output is always on. |

## Current implementation

As of `d52e7f4`:

- The text goes to `PrintingDelegates.WriteMessage`, which the host can replace. The default writes a blue line that starts with `[MSG]`.

## Example

```asm
load $0, 1.50
print $0         ; writes 1.50
```

## Related

[ReadLine](../IntegratedFunctions/ReadLine.md)
