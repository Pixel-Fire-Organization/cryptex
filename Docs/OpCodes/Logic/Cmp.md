# Cmp

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 28 (`0x1C`) |
| Category | [Comparison](../OpCodes.md) |

## Signature

```asm
cmp $A, $B
```

## Description

Compares two numbers and sets the `Compare` flag. It does not jump.

### Remarks

- The flag becomes `Equals`, `Greater` or `Less`, read as `[$A]` compared with `[$B]`.
- Follow `cmp` with a conditional jump. Each conditional jump clears the flag, so it needs its own `cmp`.
- Integers compare with integers and floats with floats. Strings cannot be compared; [`strcmp`](../String/StrCmp.md) is planned.
- Floats compare by value, so `1.50` equals `1.5`.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Left value |
| `$B` | MemoryAddress | Right value |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 2 operands | `VM2002` | Built |
| Both operands are MemoryAddress | `VM2003` | Built |
| Slots are in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Slots are inside the chunk's region | Not assigned | Missing. Regions are planned. |
| Both slots are filled with numbers of the same kind | `VM2011` | Built |
| A jump follows | Validation error, code not assigned | Missing. The check is [Proposed] for the validator. |

## Flags

Sets `Compare`. See [VM Flags](../../VM/VM%20Flags.md).

## Current implementation

As of `d52e7f4`:

- Nothing enforces that a jump follows. The flag stays set until a conditional jump reads it, even with other instructions or a `jmp` in between.

## Example

```asm
    load $0, 1
    load $1, 2
    cmp $0, $1       ; Less
    jls smaller
    load $2, 0
smaller:
    exit 0
```

## Related

[Jeq](../Logic/Jump/Jeq.md), [Jnq](../Logic/Jump/Jnq.md), [Jls](../Logic/Jump/Jls.md), [Jgr](../Logic/Jump/Jgr.md), [Jle](../Logic/Jump/Jle.md), [Jge](../Logic/Jump/Jge.md)
