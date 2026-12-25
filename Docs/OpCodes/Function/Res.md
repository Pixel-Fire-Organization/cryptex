# Res

| | |
|---|---|
| Status | [Planned] |
| Opcode | 27 (`0x1B`), reserved in the `OpCodes` enum |
| Category | [Functions](../OpCodes.md) |

## Signature

```asm
res $A
```

## Description

Sets the result of the current chunk to the value in `$A`.

### Remarks

- The result is delivered by [`ret`](Ret.md) to the slot named by the matching [`call`](Call.md).
- The slot operand is [Proposed], so that a computed value can be returned. The first version of this page gave `res` a constant (`res X`).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The value to return |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- The chunk was started by a `call`

## Example

```asm
load $0, 1
res $0
ret
```

## Open questions

- If `res` runs twice, does the last value win?

## Related

[Ret](../Function/Ret.md), [Call](../Function/Call.md)
