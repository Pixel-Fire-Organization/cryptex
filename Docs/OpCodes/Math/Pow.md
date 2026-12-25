# Pow

| | |
|---|---|
| Status | [Planned] |
| Opcode | Not assigned. The instruction is not in the code yet. |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
pow $A, $B
```

## Description

Raises the integer in `$A` to the power in `$B`. Stores the result in `$A`.

### Remarks

- `$A = [$A] ^ [$B]` (power, not XOR)
- Results grow very fast, so the size limit must be checked before the calculation.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Base and destination |
| `$B` | MemoryAddress | Exponent. Not changed. |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- Slots are in range and in region
- Both are integers
- The exponent is not negative
- Result size

## Example

```asm
load $0, 2
load $1, 10
pow $0, $1       ; 1024
```

## Related

[Mul](../Math/Mul.md)
