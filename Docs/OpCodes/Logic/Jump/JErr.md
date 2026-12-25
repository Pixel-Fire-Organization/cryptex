# JErr

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 77 (`0x4D`) |
| Category | [Jumps](../../OpCodes.md) |

## Signature

```asm
jerr L
```

## Description

Continues at label `L` if the `Error` flag is set.

### Remarks

- `L` must be in the current chunk.
- It does not clear the flag, so the code at `L` can ask for the error with [`geterror`](../../VM/GetError.md). Until then the next `jerr` jumps too.
- Unlike the other conditional jumps it needs no `cmp` before it.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `L` | Label | The instruction to continue at |

## Checks

Made in this order each time the instruction runs. A failed check stops the script. See [Execution](../../../Specs/Execution.md) and [error codes](../../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 1 operand | `VM2002` | Built |
| `L` is Label | `VM2003` | Built |
| `L` is inside the current chunk | `VM2012` | Built (validator and run time) |

## Flags

Reads `Error`.

## Example

```asm
    read $0
    jerr invalid
    exit 0
invalid:
    geterror $1
    exit 1
```

## Related

[GetError](../../VM/GetError.md), [Jmp](../../Logic/Jump/Jmp.md)
