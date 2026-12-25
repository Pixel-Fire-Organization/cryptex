# FToI

| | |
|---|---|
| Status | [Planned] |
| Opcode | Not assigned. The instruction is not in the code yet. |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
ftoi $A
```

## Description

Converts the float in `$A` to an integer.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The value to convert |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- Slots are in range and in region
- `[$A]` is a float
- Result size

## Example

```asm
load $0, 2.75
ftoi $0
```

## Open questions

- Is the fraction cut off or rounded? `div` cuts toward zero.

## Related

[IToF](../Math/IToF.md)
