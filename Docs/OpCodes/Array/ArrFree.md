# ArrFree

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Planned] |
| Opcode | 48 (`0x30`), reserved in the `OpCodes` enum |
| Category | [Arrays](../OpCodes.md) |

## Signature

```asm
arrfree $A
```

## Description

Deletes the array in `$A` and returns its memory to the memory unit.

### Remarks

- Arrays are designed in [Arrays and strings](../../Specs/ArraysAndStrings.md).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The array to delete |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- `$A` holds an array

## Example

```asm
arrfree $0
```

## Open questions

- If `load` copied the array to another slot, does that slot still work after `arrfree`?

## Related

[ArrCreate](../Array/ArrCreate.md)
