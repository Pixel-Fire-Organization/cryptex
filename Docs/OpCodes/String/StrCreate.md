# StrCreate

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Planned] |
| Opcode | 51 (`0x33`), reserved in the `OpCodes` enum |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strcreate $A, X
```

## Description

Creates a string with the size `X` in `$A`.

### Remarks

- String constants do not need it: `load $0, "text"` works today.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the string |
| `X` | Constant | Size |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- `X` is an integer within the string size limit

## Example

```asm
strcreate $0, 16
```

## Open questions

- What does the new string contain, and is the size a length or a reserved capacity?

## Related

[StrFree](../String/StrFree.md), [StrAppend](../String/StrAppend.md)
