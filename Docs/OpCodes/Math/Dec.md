# Dec

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 8 (`0x08`) |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
dec $A
```

## Description

Subtracts 1 from the integer in `$A`.

### Remarks

- `$A = [$A] - 1`
- Integers are unbounded; see [Values](../../Specs/Values.md).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The slot to change, an integer |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 1 operand | `VM2002` | Built |
| `$A` is MemoryAddress | `VM2003` | Built |
| Slot is in range and inside the chunk's region | Not assigned | Missing. A negative slot reads as empty and fails the next check; there is no upper bound. |
| `[$A]` is filled and is an integer | `VM2011` | Built |
| Result size is within the integer limit | Not assigned | Missing. Integers grow until the host runs out of memory. |

## Example

```asm
load $0, 5
dec $0           ; $0 = 4
```

## Related

[DecF](../Math/DecF.md), [Sub](../Math/Sub.md)
