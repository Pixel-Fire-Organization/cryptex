# Type

| | |
|---|---|
| Status | [Planned] |
| Opcode | Not assigned. The instruction is not in the code yet. |
| Category | [Memory](../OpCodes.md) |

## Signature

```asm
type $A, $B
```

## Description

Stores the kind of the value in `$B` in `$A`, so a script can check before it acts.

### Remarks

- `$B` may be empty. That is one of the kinds.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the kind |
| `$B` | MemoryAddress | The slot to inspect. Not changed. |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- Slots are in range and in region

## Example

```asm
readline $1
type $0, $1
```

## Open questions

- Which value stands for which kind? The code numbers the kinds Undefined 0, Integer 1, Float 2, String 3.

## Related

[Load](../Memory/Load.md)
