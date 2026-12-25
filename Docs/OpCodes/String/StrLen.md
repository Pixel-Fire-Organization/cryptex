# StrLen

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Planned] |
| Opcode | Not assigned. The instruction is not in the code yet. |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strlen $A, $B
```

## Description

Stores the length of the string in `$B` in `$A`.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the length, an integer |
| `$B` | MemoryAddress | The string. Not changed. |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- Slots are in range and in region
- `$B` holds a string

## Example

```asm
load $1, "abc"
strlen $0, $1    ; 3
```

## Open questions

- Does the length count UTF-16 units or whole characters? It must match `strchar` and `strsub`.

## Related

[StrChar](../String/StrChar.md), [StrSub](../String/StrSub.md)
