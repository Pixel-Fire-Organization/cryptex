# Swap

| | |
|---|---|
| Status | [Planned] |
| Opcode | Not assigned. The instruction is not in the code yet. |
| Category | [Memory](../OpCodes.md) |

## Signature

```asm
swap $A, $B
```

## Description

Exchanges the values of two slots.

### Remarks

- The values may be of different kinds.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | First slot |
| `$B` | MemoryAddress | Second slot |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- Slots are in range and in region
- Both slots are filled

## Example

```asm
load $0, 1
load $1, "a"
swap $0, $1
```

## Related

[Load](../Memory/Load.md)
