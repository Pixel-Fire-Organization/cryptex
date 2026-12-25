# Swap

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 75 (`0x4B`) |
| Category | [Memory](../OpCodes.md) |

## Signature

```asm
swap $A, $B
```

## Description

Exchanges the values of two slots.

### Remarks

- The values may be of different kinds.
- Needs no memory and copies nothing, not even for long strings.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | First slot |
| `$B` | MemoryAddress | Second slot |

## Checks

Made in this order each time the instruction runs. A failed check stops the script. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 2 operands | `VM2002` | Built |
| Both operands are MemoryAddress | `VM2003` | Built |
| Both slots are filled | `VM2011` | Built |

## Example

```asm
load $0, 1
load $1, "a"
swap $0, $1
```

## Related

[Load](../Memory/Load.md)
