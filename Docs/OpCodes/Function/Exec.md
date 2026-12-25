# Exec

| | |
|---|---|
| Status | [Planned] |
| Opcode | 24 (`0x18`), reserved in the `OpCodes` enum |
| Category | [Functions](../OpCodes.md) |

## Signature

```asm
exec $A, E
```

## Description

Calls the hook `E`, a function the host application registered, and stores its result in `$A`.

### Remarks

- The script must declare the hook. A script can call only what it declared.
- Arguments come from the preceding [`arg`](Arg.md) instructions.
- An exception thrown by the hook becomes a script error [Proposed].
- Hooks are designed in [Hooks](../../Specs/Hooks.md).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the result |
| `E` | External | A hook declared by the script |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- `E` is a declared hook
- Argument count and types match the hook's signature
- The result has the declared type

## Example

```asm
load $0, 25
arg $0
exec $1, Player::Heal
```

## Open questions

- What does `$A` hold when the hook returns nothing?
- `External` does not exist in `InstructionArgumentType` yet. Which number does it get?

## Related

[Arg](../Function/Arg.md), [Call](../Function/Call.md)
