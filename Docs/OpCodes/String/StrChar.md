# StrChar

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Planned] |
| Opcode | 56 (`0x38`), reserved in the `OpCodes` enum |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strchar $A, $B, X
```

## Description

Stores the character at position `X` of the string in `$B` in `$A`.

### Remarks

- Positions run from 0 to the string's length - 1.
- If the position is outside the string, the `Error` flag is set.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the character |
| `$B` | MemoryAddress | The string. Not changed. |
| `X` | Constant | Position |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- `$B` holds a string
- `X` is inside the string

## Flags

Sets `Error` when the position is outside the string.

## Example

```asm
load $1, "abc"
strchar $0, $1, 0
```

## Open questions

- Is the result a string of length 1 or a character code?
- Does a position count UTF-16 units or whole characters?

## Related

[StrSub](../String/StrSub.md), [StrLen](../String/StrLen.md)
