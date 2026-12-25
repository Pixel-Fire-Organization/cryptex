# JErr

| | |
|---|---|
| Status | [Planned] |
| Opcode | Not assigned. The instruction is not in the code yet. |
| Category | [Jumps](../../OpCodes.md) |

## Signature

```asm
jerr L
```

## Description

Continues at label `L` if the `Error` flag is set.

### Remarks

- `L` must be in the current chunk.
- It saves reading the code with [`geterror`](../../VM/GetError.md) and comparing it with 0.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `L` | Label | The instruction to continue at |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../../Specs/Execution.md) on operand count and types also apply.

- Slots are in range and in region
- `L` is inside the current chunk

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

## Open questions

- Does `jerr` clear the flag? The design says that `geterror` clears it, which suggests that `jerr` does not.

## Related

[GetError](../../VM/GetError.md), [Jmp](../../Logic/Jump/Jmp.md)
