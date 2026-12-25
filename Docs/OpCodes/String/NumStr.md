# NumStr

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Planned] |
| Opcode | Not assigned. The instruction is not in the code yet. |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
numstr $A, $B
```

## Description

Converts the number in `$B` to a string in `$A`. The reverse of [`strnum`](StrNum.md).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the string |
| `$B` | MemoryAddress | The number. Not changed. |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- Slots are in range and in region
- `$B` holds a number
- The text is within the length limit

## Example

```asm
load $1, 42
numstr $0, $1    ; "42"
```

## Open questions

- Does the text match what `print` writes, including the scale of floats?

## Related

[StrNum](../String/StrNum.md), [Print](../IntegratedFunctions/Print.md)
