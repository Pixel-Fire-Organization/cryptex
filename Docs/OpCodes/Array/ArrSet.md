# ArrSet

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 50 (`0x32`) |
| Category | [Arrays](../OpCodes.md) |

## Signature

```asm
arrset $A, $B, X
```

## Description

Sets element `X` of the array in `$B` to the value in `$A`.

### Remarks

- `$A` is the **source** here, unlike in most instructions.
- The first element has index 0.
- The first value that is not empty decides the kind of all elements. This does not change when the elements are emptied.
- An empty `$A` empties the element.
- See [Arrays and strings](../../Specs/ArraysAndStrings.md) for the rules of arrays.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The value to store |
| `$B` | MemoryAddress | The array to change |
| `X` | Constant or MemoryAddress | Index |

## Checks

Made in this order each time the instruction runs. A failed check stops the script. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 3 operands | `VM2002` | Built |
| `$A` and `$B` are MemoryAddress, `X` is MemoryAddress or Constant | `VM2003` | Built |
| `$B` holds an array | `VM2011` | Built |
| `X` is an integer | `VM2011` | Built |
| `X` is from 0 to length - 1 | `VM2030` | Built |
| The value has the kind of the other elements, or is empty | `VM2011` | Built |
| The new value fits in the memory limit | `VM2024` | Built |

## Example

```asm
load $0, 42
arrset $0, $1, 5
```

## Related

[ArrAccess](../Array/ArrAccess.md), [ArrCreate](../Array/ArrCreate.md)
