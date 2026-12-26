# Call

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 25 (`0x19`) |
| Category | [Functions](../OpCodes.md) |

## Signature

```asm
call $A, L
```

## Description

Pauses the current chunk, runs the chunk `L`, and stores that chunk's result in `$A`.

### Remarks

- Execution continues after the `call` when the called chunk runs [`ret`](Ret.md).
- The called chunk has its own slots. The arguments from the preceding [`arg`](Arg.md) instructions are in the first ones.
- `L` is the index of a chunk, not of an instruction as in a jump. In [text assembly](../../Specs/Assembly.md) it is the name of the chunk.
- `$A` is emptied if the called chunk sets no result.
- See [Functions](../../Specs/Functions.md) for all rules.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the result |
| `L` | Label | The chunk to run |

## Checks

Made in this order each time the instruction runs. A failed check stops the script. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 2 operands | `VM2002` | Built |
| `$A` is MemoryAddress, `L` is Label | `VM2003` | Built |
| The chunk exists | `VM2000` | Built (validator and run time) |
| Call depth is within the limit | `VM2027` | Built. 1,000 by default. |
| The call fits in the memory limit | `VM2024` | Built |

## Example

```asm
call $0, heal_once
```

## Related

[Ret](../Function/Ret.md), [Res](../Function/Res.md), [Arg](../Function/Arg.md)
