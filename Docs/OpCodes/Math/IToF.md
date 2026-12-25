# IToF

| | |
|---|---|
| Status | [Planned] |
| Opcode | Not assigned. The instruction is not in the code yet. |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
itof $A
```

## Description

Converts the integer in `$A` to a float.

### Remarks

- Today there is no conversion at all, so an integer and a float can never be used together.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The value to convert |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- Slots are in range and in region
- `[$A]` is an integer
- The integer fits in a float (about ±7.9 × 10^28)

## Example

```asm
load $0, 5
itof $0          ; 5 as a float
```

## Open questions

- An integer with more than 28 digits may not fit exactly. Is it rounded or refused?

## Related

[FToI](../Math/FToI.md)
