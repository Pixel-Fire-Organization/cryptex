# Res

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 27 (`0x1B`) |
| Category | [Functions](../OpCodes.md) |

## Signature

```asm
res $A
```

## Description

Sets the result of the current chunk to the value in `$A`.

### Remarks

- [`ret`](Ret.md) delivers the result to the slot named by the matching [`call`](Call.md).
- The chunk goes on after `res`. If it runs `res` again, the last value counts.
- The value is copied. Later changes of `$A` do not matter.
- See [Functions](../../Specs/Functions.md) for all rules.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The value to return |

## Checks

Made in this order each time the instruction runs. A failed check stops the script. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 1 operand | `VM2002` | Built |
| `$A` is MemoryAddress | `VM2003` | Built |
| The chunk was started by a `call` | `VM2029` | Built |
| The result fits in the memory limit | `VM2024` | Built |

## Example

```asm
load $0, 1
res $0
ret
```

## Related

[Ret](../Function/Ret.md), [Call](../Function/Call.md)
