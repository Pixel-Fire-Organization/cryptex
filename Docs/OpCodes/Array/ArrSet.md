# ArrSet

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Planned] |
| Opcode | 50 (`0x32`), reserved in the `OpCodes` enum |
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
- [Proposed]: the index may also come from a slot, so that a loop can walk an array.
- Arrays are designed in [Arrays and strings](../../Specs/ArraysAndStrings.md).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The value to store |
| `$B` | MemoryAddress | The array to change |
| `X` | Constant | Index |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- `$B` holds an array
- `X` is from 0 to length - 1
- The new value fits in the memory limit

## Example

```asm
load $0, 42
arrset $0, $1, 5
```

## Open questions

- Is storing an empty `$A` allowed?

## Related

[ArrAccess](../Array/ArrAccess.md), [ArrCreate](../Array/ArrCreate.md)
