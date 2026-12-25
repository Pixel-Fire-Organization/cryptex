# ArrLen

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Planned] |
| Opcode | 49 (`0x31`), reserved in the `OpCodes` enum |
| Category | [Arrays](../OpCodes.md) |

## Signature

```asm
arrlen $A, $B
```

## Description

Stores the number of elements of the array in `$B` in `$A`.

### Remarks

- Arrays are designed in [Arrays and strings](../../Specs/ArraysAndStrings.md).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the length, an integer |
| `$B` | MemoryAddress | The array |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- `$B` holds an array

## Example

```asm
arrlen $0, $1
```

## Related

[ArrCreate](../Array/ArrCreate.md), [ArrAccess](../Array/ArrAccess.md)
