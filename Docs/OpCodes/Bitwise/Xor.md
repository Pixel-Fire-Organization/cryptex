# Xor

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 40 (`0x28`) |
| Category | [Bitwise](../OpCodes.md) |

## Signature

```asm
xor $A, $B
```

## Description

Combines two integers with bitwise XOR. Stores the result in `$A`.

### Remarks

- `$A = [$A] ^ [$B]`
- Negative numbers behave as two's complement with an endless sign extension.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Left operand and destination, an integer |
| `$B` | MemoryAddress | Right operand, an integer. Not changed. |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 2 operands | `VM2002` | Built |
| Both operands are MemoryAddress | `VM2003` | Built |
| Slots are in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Slots are inside the chunk's region | Not assigned | Missing. Regions are planned. |
| `[$A]` and `[$B]` are filled and are integers | `VM2011` | Built |

## Example

```asm
load $0, 6
load $1, 3
xor $0, $1       ; $0 = 5
```

## Related

[And](../Bitwise/And.md), [Or](../Bitwise/Or.md), [Not](../Bitwise/Not.md)
