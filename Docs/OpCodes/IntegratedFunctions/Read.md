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

- Invalid input sets the `Error` flag and execution continues. Check it with [`geterror`](../VM/GetError.md).
- Console access is meant to be off unless the host enables it [Proposed]. See [Console input and output](../../Specs/ConsoleIO.md).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the integer |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 1 operand | `VM2002` | Built |
| `$A` is MemoryAddress | `VM2003` | Built |
| The host enabled input | Not assigned | Missing. Input is always on. |
| The input is valid | Sets the `Error` flag with `VM2014` | Built |
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Slot is inside the chunk's region | Not assigned | Missing. Regions are planned. |

## Flags

Sets `Error` when the input is invalid. See [VM Flags](../../VM/VM%20Flags.md).

## Current implementation

As of `d52e7f4`:

- **Differs from the design:** the code reads a whole **line** and parses it as an integer of any size. `42` stores 42; `A`, `4.5` and an empty line set the flag ([G1](../../Specs/ImplementationGaps.md)).
- On invalid input `$A` keeps its old value.
- The end of the input counts as an empty line.

## Example

```asm
read $1
geterror $2      ; 0 if the input was valid
```

## Open questions

- Is the integer the character's code (`7` gives 55) or its digit value (`7` gives 7)? This also decides which input is invalid.

## Related

[ReadLine](../IntegratedFunctions/ReadLine.md), [GetError](../VM/GetError.md)
