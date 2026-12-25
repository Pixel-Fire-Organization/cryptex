# Arg

| | |
|---|---|
| Status | [Planned] |
| Opcode | 23 (`0x17`), reserved in the `OpCodes` enum |
| Category | [Functions](../OpCodes.md) |

## Signature

```asm
arg $A
```

## Description

Adds the value in `$A` to the arguments of the next [`call`](Call.md) or [`exec`](Exec.md).

### Remarks

- Arguments are passed in the order of their `arg` instructions.
- Functions are designed in [Functions](../../Specs/Functions.md).
- The operand is [Proposed]. The first idea for this opcode had none, and it is still marked as work in progress.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The value to pass |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- The number of pending arguments is within the limit

## Example

```asm
load $0, 25
arg $0
exec $1, Player::Heal
```

## Open questions

- Where does the called chunk find its arguments?
- What happens to arguments that are still pending when the chunk ends without a `call` or `exec`?

## Related

[Call](../Function/Call.md), [Exec](../Function/Exec.md)
