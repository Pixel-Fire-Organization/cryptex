# Read

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 58 (`0x3A`) |
| Category | [Integrated functions](../OpCodes.md) |

## Signature

```asm
read $A
```

## Description

Reads one character and stores it in `$A` as an integer.

### Remarks

- The integer is the code of the character: `7` gives 55. It is a UTF-16 unit, so a character such as an emoji takes two reads.
- Every character counts, also line breaks. After typing `7` and Enter, the next `read` gets the line break.
- At the end of the input, or if the host gives the script no input, the `Error` flag is set and `$A` keeps its value. Check it with [`geterror`](../VM/GetError.md). See [Console input and output](../../Specs/ConsoleIO.md).
- Read numbers with [`readline`](ReadLine.md) and [`strnum`](../String/StrNum.md) [Planned].

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the code of the character |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 1 operand | `VM2002` | Built |
| `$A` is MemoryAddress | `VM2003` | Built |
| The host enabled input, and it is not at its end | Sets the `Error` flag with `VM2037` | Built |
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Slot is inside the chunk's region | `VM2023` | Missing. Regions are planned. |

## Flags

Sets `Error` when there is no input. See [VM Flags](../../VM/VM%20Flags.md).

## Example

```asm
read $1
geterror $2      ; 0 if there was a character
```

## Related

[ReadLine](../IntegratedFunctions/ReadLine.md), [GetError](../VM/GetError.md)
