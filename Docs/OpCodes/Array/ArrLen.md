# ArrLen

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 49 (`0x31`) |
| Category | [Arrays](../OpCodes.md) |

## Signature

```asm
arrlen $A, $B
```

## Description

Stores the number of elements of the array in `$B` in `$A`.

### Remarks

- Empty elements count too.
- See [Arrays and strings](../../Specs/ArraysAndStrings.md) for the rules of arrays.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the length, an integer |
| `$B` | MemoryAddress | The array |

## Checks

Made in this order each time the instruction runs. A failed check stops the script. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 2 operands | `VM2002` | Built |
| Both operands are MemoryAddress | `VM2003` | Built |
| `$B` holds an array | `VM2011` | Built |

## Example

```asm
arrlen $0, $1
```

## Related

[ArrCreate](../Array/ArrCreate.md), [ArrAccess](../Array/ArrAccess.md)
