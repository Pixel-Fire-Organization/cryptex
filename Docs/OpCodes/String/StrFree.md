# StrFree

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Planned] |
| Opcode | 54 (`0x36`), reserved in the `OpCodes` enum |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strfree $A
```

## Description

Deletes the string in `$A`.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The string to delete |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- `$A` holds a string

## Example

```asm
strfree $0
```

## Open questions

- How does it differ from [`free`](../Memory/Free.md), which already empties a slot that holds a string?

## Related

[StrCreate](../String/StrCreate.md), [Free](../Memory/Free.md)
