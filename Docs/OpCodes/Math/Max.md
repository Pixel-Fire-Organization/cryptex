# Max

| | |
|---|---|
| Status | [Planned] |
| Opcode | Not assigned. The instruction is not in the code yet. |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
max $A, $B
```

## Description

Keeps the larger of the two numbers in `$A`.

### Remarks

- Works for two integers or two floats.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | First number and destination |
| `$B` | MemoryAddress | Second number. Not changed. |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- Slots are in range and in region
- Both are numbers of the same kind

## Example

```asm
load $0, 5
load $1, 3
max $0, $1       ; 5
```

## Related

[Min](../Math/Min.md), [Cmp](../Logic/Cmp.md)
