# StrSub

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Planned] |
| Opcode | 52 (`0x34`), reserved in the `OpCodes` enum |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strsub $A, $B, X, Y
```

## Description

Copies the part of the string in `$B` from `X` to `Y` into `$A`.

### Remarks

- Positions start at 0.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the substring |
| `$B` | MemoryAddress | The source string. Not changed. |
| `X` | Constant | Start position |
| `Y` | Constant | End position |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- `$B` holds a string
- `X` and `Y` are inside the string and in order

## Example

```asm
load $1, "hello world"
strsub $0, $1, 6, 7
```

## Open questions

- Is the character at `Y` part of the result?

## Related

[StrChar](../String/StrChar.md), [StrLen](../String/StrLen.md)
