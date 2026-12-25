# ArrAccess

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 46 (`0x2E`) |
| Category | [Arrays](../OpCodes.md) |

## Signature

```asm
arraccess $A, $B, X
```

## Description

Copies element `X` of the array in `$B` into `$A`.

### Remarks

- The first element has index 0.
- With the index in a slot, a loop can walk the array.
- An empty element empties `$A`.
- If the element is an array itself, it is shared and not copied.
- Earlier versions of this page called the instruction `arrget`.
- See [Arrays and strings](../../Specs/ArraysAndStrings.md) for the rules of arrays.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the element |
| `$B` | MemoryAddress | The array |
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
| The element fits in the memory limit | `VM2024` | Built |

## Example

```asm
arraccess $0, $1, 3
```

## Related

[ArrSet](../Array/ArrSet.md), [ArrLen](../Array/ArrLen.md)
