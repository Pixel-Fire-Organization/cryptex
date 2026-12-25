# Free

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 43 (`0x2B`) |
| Category | [Memory](../OpCodes.md) |

## Signature

```asm
free $A
```

## Description

Empties slot `$A`.

### Remarks

- An empty slot has no value. Instructions that need a value fail on it.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | The slot to empty |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 1 operand | `VM2002` | Built |
| `$A` is MemoryAddress | `VM2003` | Built |
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Slot is inside the chunk's region | Not assigned | Missing. Regions are planned. |

## Current implementation

As of `d52e7f4`:

- Freeing a slot that is already empty fails with `VM2007`. `load` from an empty slot empties `$A` without that error.
- The page that holds the slot stays allocated.

## Example

```asm
load $0, 5
free $0          ; $0 is empty
```

## Open questions

- The design does not list "slot is filled" as a check for `free`. Should freeing an empty slot stay an error?

## Related

[Load](../Memory/Load.md)
