# StrFind

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Planned] |
| Opcode | Not assigned. The instruction is not in the code yet. |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strfind $A, $B, $C
```

## Description

Stores the position of the string in `$C` inside the string in `$B` in `$A`, or -1 if it does not occur.

### Remarks

- Positions start at 0.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the position, an integer |
| `$B` | MemoryAddress | The string to search |
| `$C` | MemoryAddress | The string to find |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- Slots are in range and in region
- `$B` and `$C` hold strings

## Example

```asm
load $1, "hello"
load $2, "lo"
strfind $0, $1, $2   ; 3
```

## Open questions

- What is the position of an empty string?

## Related

[StrSub](../String/StrSub.md), [StrLen](../String/StrLen.md)
