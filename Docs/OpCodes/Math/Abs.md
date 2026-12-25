# Abs

| | |
|---|---|
| Status | [Planned] |
| Opcode | Not assigned. The instruction is not in the code yet. |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
abs $A
```

## Description

Replaces the number in `$A` with its absolute value.

### Remarks

- Works for integers and floats.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The number to change |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- Slots are in range and in region
- `[$A]` is a number
- Result size

## Example

```asm
load $0, -5
abs $0           ; 5
```

## Related

[Neg](../Math/Neg.md)
