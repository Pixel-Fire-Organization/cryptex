# ArrCreate

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Planned] |
| Opcode | 47 (`0x2F`), reserved in the `OpCodes` enum |
| Category | [Arrays](../OpCodes.md) |

## Signature

```asm
arrcreate $A, X
```

## Description

Creates an array with `X` elements in `$A`.

### Remarks

- The size counts against the memory limit when the array is created.
- Arrays are designed in [Arrays and strings](../../Specs/ArraysAndStrings.md).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the array |
| `X` | Constant | Number of elements |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- `X` is an integer that is not negative
- The array fits in the memory limit

## Example

```asm
arrcreate $0, 10
```

## Open questions

- What do new elements hold?
- May one array mix integers, floats and strings?

## Related

[ArrFree](../Array/ArrFree.md), [ArrLen](../Array/ArrLen.md)
