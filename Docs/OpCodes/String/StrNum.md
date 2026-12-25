# StrNum

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| | |
|---|---|
| Status | [Planned] |
| Opcode | 55 (`0x37`), reserved in the `OpCodes` enum |
| Category | [Strings](../OpCodes.md) |

## Signature

```asm
strnum $A, $B
```

## Description

Parses the string in `$B` as a number and stores it in `$A`.

### Remarks

- If the string is not a number, the `Error` flag is set, so the script can recover with [`geterror`](../VM/GetError.md).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the number |
| `$B` | MemoryAddress | The string. Not changed. |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- `$B` holds a string
- The string holds a number

## Flags

Sets `Error` when the text is not a number.

## Example

```asm
load $1, "42"
strnum $0, $1
```

## Open questions

- Which texts become integers and which become floats? The source notation uses a decimal point to tell them apart.

## Related

[NumStr](../String/NumStr.md), [GetError](../VM/GetError.md)
