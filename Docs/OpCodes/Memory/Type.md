# Type

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 76 (`0x4C`) |
| Category | [Memory](../OpCodes.md) |

## Signature

```asm
type $A, $B
```

## Description

Stores the kind of the value in `$B` in `$A`, so a script can check before it acts.

### Remarks

- `$B` may be empty. That is one of the kinds.

| Number | Kind |
|---:|---|
| 0 | Empty |
| 1 | Integer |
| 2 | Float |
| 3 | String |
| 4 | Array |

These are the numbers of the [kinds](../../Specs/Values.md), which do not change.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the kind |
| `$B` | MemoryAddress | The slot to inspect. Not changed. |

## Checks

Made in this order each time the instruction runs. A failed check stops the script. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 2 operands | `VM2002` | Built |
| Both operands are MemoryAddress | `VM2003` | Built |

## Example

```asm
readline $1
type $0, $1
```

## Related

[Load](../Memory/Load.md)
