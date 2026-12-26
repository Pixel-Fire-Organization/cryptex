# ArrCreate

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 47 (`0x2F`) |
| Category | [Arrays](../OpCodes.md) |

## Signature

```asm
arrcreate $A, X
```

## Description

Creates an array with `X` elements in `$A`.

### Remarks

- All elements are empty at first.
- The size counts against the memory limit when the array is created. It cannot change later.
- A length of 0 is allowed.
- The validator checks a constant `X` too.
- See [Arrays and strings](../../Specs/ArraysAndStrings.md) for the rules of arrays.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the array |
| `X` | Constant or MemoryAddress | Number of elements |

## Checks

Made in this order each time the instruction runs. A failed check stops the script. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 2 operands | `VM2002` | Built |
| `$A` is MemoryAddress, `X` is MemoryAddress or Constant | `VM2003` | Built |
| `X` is an integer | `VM2011` | Built |
| `X` is not negative | `VM2012` | Built |
| The array fits in the memory limit | `VM2024` | Built |

## Example

```asm
arrcreate $0, 10
```

## Related

[ArrFree](../Array/ArrFree.md), [ArrLen](../Array/ArrLen.md)
