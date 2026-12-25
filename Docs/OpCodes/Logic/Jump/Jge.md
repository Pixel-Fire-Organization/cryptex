# Jge

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 34 (`0x22`) |
| Category | [Jumps](../../OpCodes.md) |

## Signature

```asm
jge L
```

## Description

Continues at label `L` if the left value was greater than or equal to the right.

### Remarks

- The flag comes from a preceding [`cmp`](../Cmp.md).
- Jumps when the flag is `Greater` or `Equals`.
- The flag is cleared whether or not the jump is taken.
- If the flag is `None`, because no `cmp` came first, the jump is not taken.
- `L` must be in the current chunk.
- A label is stored as the zero-based index of an instruction in the chunk.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `L` | Label | The instruction to continue at |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../../Specs/Execution.md) and [error codes](../../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 1 operand | `VM2002` | Built |
| `L` is Label | `VM2003` | Built |
| `L` is inside the current chunk | `InvalidJumpTarget` from the validator, `VM2012` when the jump is taken | Built (validator and run time) |
| A `cmp` comes directly before, and no other jump leads here | `MissingComparison` from the validator | Built. Not checked at run time, where the jump is then not taken. |

## Flags

Reads and clears `Compare`. See [VM Flags](../../../VM/VM%20Flags.md).

## Current implementation

As of `d52e7f4`:

- A label may not point just past the last instruction. End the chunk with `exit 0` to give such a jump a target.

## Example

```asm
    load $0, 5
    load $1, 5
    cmp $0, $1       ; Equals
    jge target
    load $2, 0       ; skipped
target:
    load $3, 1       ; $3 = 1
```

## Related

[Cmp](../../Logic/Cmp.md), [Jmp](../../Logic/Jump/Jmp.md)
