# Ret

| | |
|---|---|
| Status | [Planned] |
| Opcode | 26 (`0x1A`), reserved in the `OpCodes` enum |
| Category | [Functions](../OpCodes.md) |

## Signature

```asm
ret
```

## Description

Ends the current chunk and returns to the chunk that called it.

### Remarks

- Clears the slots the chunk used, so nothing leaks between calls.
- The value set by [`res`](Res.md) goes to the slot named by the `call`.
- Functions are designed in [Functions](../../Specs/Functions.md).

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- There is a matching `call`

## Example

```asm
res $0
ret
```

## Open questions

- What does `ret` do in the entry chunk? The first version of this page said that execution stops; the design requires a matching `call`.
- What happens when a called chunk reaches its end without `ret`?

## Related

[Call](../Function/Call.md), [Res](../Function/Res.md)
