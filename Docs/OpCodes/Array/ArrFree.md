# ArrFree

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 48 (`0x30`) |
| Category | [Arrays](../OpCodes.md) |

## Signature

```asm
arrfree $A
```

## Description

Empties `$A`, which must hold an array.

### Remarks

- Works like [`free`](../Memory/Free.md), but refuses everything except an array.
- Other slots and arrays that hold the same array keep it.
- The memory is given back when nothing holds the array any more.
- See [Arrays and strings](../../Specs/ArraysAndStrings.md) for the rules of arrays.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The array to delete |

## Checks

Made in this order each time the instruction runs. A failed check stops the script. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 1 operand | `VM2002` | Built |
| The operand is MemoryAddress | `VM2003` | Built |
| `$A` holds an array | `VM2011` | Built |

## Example

```asm
arrfree $0
```

## Related

[ArrCreate](../Array/ArrCreate.md)
