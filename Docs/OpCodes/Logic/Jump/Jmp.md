# Jmp

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 29 (`0x1D`) |
| Category | [Jumps](../../OpCodes.md) |

## Signature

```asm
jmp L
```

## Description

Continues at label `L` always.

### Remarks

- Does not read or clear the `Compare` flag.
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
| `L` is inside the current chunk | `VM2012`, when the jump is taken | Built at run time. The validator does not check it (A2 in [Design](../../../Specs/Design.md)). |

## Flags

None.

## Current implementation

As of `d52e7f4`:

- A label may not point just past the last instruction. End the chunk with `exit 0` to give such a jump a target.

## Example

```asm
    jmp target
    load $0, 1       ; skipped
target:
    load $1, 2       ; $1 = 2
```

## Related

[Cmp](../../Logic/Cmp.md)
