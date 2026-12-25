# StrCmp

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Planned] |
| Opcode | Not assigned. The instruction is not in the code yet. |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strcmp $A, $B
```

## Description

Compares two strings and sets the `Compare` flag.

### Remarks

- Follow it with a conditional jump, as with [`cmp`](../Logic/Cmp.md).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Left string |
| `$B` | MemoryAddress | Right string |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- Slots are in range and in region
- Both slots hold strings

## Flags

Sets `Compare`.

## Example

```asm
    load $0, "a"
    load $1, "b"
    strcmp $0, $1
    jeq same
    exit 1
same:
    exit 0
```

## Open questions

- Which order decides less and greater? Comparing character codes gives the same result on every system.

## Related

[Cmp](../Logic/Cmp.md), [Jeq](../Logic/Jump/Jeq.md)
