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
- An empty line gives an empty string.
- At the end of the input, or if the host gives the script no input, the `Error` flag is set and `$A` keeps its value. Check it with [`geterror`](../VM/GetError.md). See [Console input and output](../../Specs/ConsoleIO.md).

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
| The host enabled input, and it is not at its end | Sets the `Error` flag with `VM2037` | Built |
| The line fits in the memory that is left | `VM2024` | Built. Checked while reading. |

## Example

```asm
readline $1
print $1
```

## Related

[Read](../IntegratedFunctions/Read.md), [Print](../IntegratedFunctions/Print.md)
