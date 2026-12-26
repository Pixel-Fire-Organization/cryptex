# Not

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 41 (`0x29`) |
| Category | [Bitwise](../OpCodes.md) |

## Signature

```asm
not $A
```

## Description

Inverts every bit of the integer in `$A`.

### Remarks

- `$A = ~[$A]`
- For any integer this equals `-[$A] - 1`.
- This is not a logical NOT: `not` of 1 is -2.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The integer to change |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 1 operand | `VM2002` | Built |
| `$A` is MemoryAddress | `VM2003` | Built |
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Slot is inside the chunk's region | Not assigned | Missing. Regions are planned. |
| `[$A]` is filled and is an integer | `VM2011` | Built |

## Example

```asm
load $0, 5
not $0           ; $0 = -6
```

## Related

[And](../Bitwise/And.md), [Or](../Bitwise/Or.md), [Xor](../Bitwise/Xor.md)
