# Exec

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 24 (`0x18`) |
| Category | [Functions](../OpCodes.md) |

## Signature

```asm
exec $A, E
```

## Description

Calls the hook `E`, a function the host application registered, and stores its result in `$A`.

### Remarks

- The script must declare the hook, and the application must attach it before the run. A script can call only what it declared.
- Arguments come from the preceding [`arg`](Arg.md) instructions. They are used up by the call.
- `$A` is emptied if the hook has no result.
- An exception thrown by the hook stops the script.
- See [Hooks](../../Specs/Hooks.md) for all rules.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the result |
| `E` | External | A hook declared by the script |

## Checks

Made in this order each time the instruction runs. A failed check stops the script. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Exactly 2 operands | `VM2002` | Built |
| `$A` is MemoryAddress, `E` is External | `VM2003` | Built |
| `E` is a declared hook | `VM2033` | Built (validator and run time) |
| Argument count and types match the signature | `VM2034` | Built |
| Integers fit in the C# type of their parameter | `VM2012` | Built |
| The hook throws no exception | `VM2035` | Built |
| The result has the declared type | `VM2034` | Built |
| The result fits in the limits | `VM2017`, `VM2024` | Built |

## Example

```asm
load $0, 25
arg $0
exec $1, Player::Heal
```

## Related

[Arg](../Function/Arg.md), [Call](../Function/Call.md)
