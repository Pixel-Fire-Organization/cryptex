# Call

| | |
|---|---|
| Status | [Planned] |
| Opcode | 25 (`0x19`), reserved in the `OpCodes` enum |
| Category | [Functions](../OpCodes.md) |

## Signature

```asm
call $A, L
```

## Description

Pauses the current chunk, runs the chunk `L`, and stores that chunk's result in `$A`.

### Remarks

- Execution continues after the `call` when the called chunk runs [`ret`](Ret.md).
- Arguments come from the preceding [`arg`](Arg.md) instructions.
- Functions are designed in [Functions](../../Specs/Functions.md).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the result |
| `L` | Label | The chunk to run |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- The chunk exists
- Call depth is within the limit

## Example

```asm
call $0, heal_once
```

## Open questions

- How is a chunk encoded? A jump label is an instruction index, but a chunk has a name.
- What does `$A` hold when the called chunk never runs `res`?

## Related

[Ret](../Function/Ret.md), [Res](../Function/Res.md), [Arg](../Function/Arg.md)
