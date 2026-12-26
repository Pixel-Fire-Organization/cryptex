# Pow

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 70 (`0x46`) |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
pow $A, $B
```

## Description

Raises the integer in `$A` to the power in `$B`. Stores the result in `$A`.

### Remarks

- `$A = [$A] ^ [$B]` (power, not XOR)
- `0 ^ 0` is 1.
- With the base 0, 1 or -1 every exponent works. For other bases the size limit ends it soon.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Base and destination |
| `$B` | MemoryAddress | Exponent. Not changed. |

## Checks

Made in this order each time the instruction runs. A failed check stops the script. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 2 operands | `VM2002` | Built |
| Both operands are MemoryAddress | `VM2003` | Built |
| Both slots hold integers | `VM2011` | Built |
| The exponent is not negative | `VM2012` | Built |
| The result is within the size limit. Checked before the calculation, as far as that is possible. | `VM2017` | Built |

## Example

```asm
load $0, 2
load $1, 10
pow $0, $1       ; 1024
```

## Related

[Mul](../Math/Mul.md)
