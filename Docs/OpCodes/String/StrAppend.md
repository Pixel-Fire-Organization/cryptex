# StrAppend

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Planned] |
| Opcode | 53 (`0x35`), reserved in the `OpCodes` enum |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strappend $A, $B
```

## Description

Appends the string in `$B` to the end of the string in `$A`.

### Remarks

- `$A = [$A] + [$B]`

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The string to extend |
| `$B` | MemoryAddress | The string to append. Not changed. |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- Both slots hold strings
- The result fits in the memory limit

## Example

```asm
load $0, "foo"
load $1, "bar"
strappend $0, $1     ; "foobar"
```

## Related

[StrLen](../String/StrLen.md), [NumStr](../String/NumStr.md)
