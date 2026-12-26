# Arg

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 23 (`0x17`) |
| Category | [Functions](../OpCodes.md) |

## Signature

```asm
arg $A
```

## Description

Adds the value in `$A` to the arguments of the next [`call`](Call.md) or [`exec`](Exec.md) [Planned].

### Remarks

- The called chunk finds its arguments in `$0`, `$1` and so on, in the order of the `arg` instructions.
- The value is copied. Later changes of `$A` do not matter.
- An empty slot can be passed.
- Arguments that no call used are dropped when the chunk returns.
- See [Functions](../../Specs/Functions.md) for all rules.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The value to pass |

## Checks

Made in this order each time the instruction runs. A failed check stops the script. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 1 operand | `VM2002` | Built |
| `$A` is MemoryAddress | `VM2003` | Built |
| The call has not too many arguments | `VM2028` | Built. 255 by default. |
| The argument fits in the memory limit | `VM2024` | Built |

## Example

```asm
load $0, 25
arg $0
call $1, heal    ; $0 is 25 in the chunk heal
```

## Related

[Call](../Function/Call.md), [Exec](../Function/Exec.md)
