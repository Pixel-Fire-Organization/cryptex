# ArrAccess

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Planned] |
| Opcode | 46 (`0x2E`), reserved in the `OpCodes` enum |
| Category | [Arrays](../OpCodes.md) |

## Signature

```asm
arraccess $A, $B, X
```

## Description

Copies element `X` of the array in `$B` into `$A`.

### Remarks

- The first element has index 0.
- [Proposed]: the index may also come from a slot, so that a loop can walk an array.
- Earlier versions of this page called the instruction `arrget`.
- Arrays are designed in [Arrays and strings](../../Specs/ArraysAndStrings.md).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the element |
| `$B` | MemoryAddress | The array |
| `X` | Constant | Index |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- `$B` holds an array
- `X` is from 0 to length - 1

## Example

```asm
arraccess $0, $1, 3
```

## Open questions

- What does reading an element that was never set return?

## Related

[ArrSet](../Array/ArrSet.md), [ArrLen](../Array/ArrLen.md)
