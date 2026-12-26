# ReadLine

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 59 (`0x3B`) |
| Category | [Integrated functions](../OpCodes.md) |

## Signature

```asm
readline $A
```

## Description

Reads a line of text, up to the Enter key, and stores it in `$A` as a string.

### Remarks

- The line break is not part of the string.
- Console access is meant to be off unless the host enables it [Proposed]. See [Console input and output](../../Specs/ConsoleIO.md).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the string |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 1 operand | `VM2002` | Built |
| `$A` is MemoryAddress | `VM2003` | Built |
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Slot is inside the chunk's region | `VM2023` | Missing. Regions are planned. |
| The host enabled input | Not assigned | Missing. Input is always on. |
| The line fits in the memory that is left | `VM2024` | Built. Checked while reading. |

## Current implementation

As of `d52e7f4`:

- At the end of the input it stores an empty string, so a script cannot tell that from an empty line.

## Example

```asm
readline $1
print $1
```

## Related

[Read](../IntegratedFunctions/Read.md), [Print](../IntegratedFunctions/Print.md)
