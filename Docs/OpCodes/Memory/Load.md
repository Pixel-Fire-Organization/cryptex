# Load

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 42 (`0x2A`) |
| Category | [Memory](../OpCodes.md) |

## Signature

```asm
load $A, $B
load $A, X
```

## Description

Sets `$A` to the value of the second operand.

### Remarks

- `load $A, $B` copies the value in `$B`. `$B` is not changed.
- If `$B` is empty, `$A` becomes empty too.
- `load $A, X` stores a constant, which may be an integer, a float or a string.
- Both forms are one opcode. The type of the second operand selects the form.
- Loading over a filled slot replaces its value, even with another kind.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Destination |
| `$B` | MemoryAddress | Source slot (first form) |
| `X` | Constant | Source constant (second form) |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 2 operands | `VM2002` | Built |
| `$A` is MemoryAddress, the second operand is MemoryAddress or Constant | `VM2003` | Built |
| `X` is an index into the constants block | `VM2006` | Built (validator and run time) |
| Slots are in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Slots are inside the chunk's region | Not assigned | Missing. Regions are planned. |
| The value fits in the memory limit | Not assigned | Missing. See [Memory](../../Specs/Memory.md). |

## Example

```asm
load $0, 42       ; $0 = 42
load $1, $0       ; $1 = 42
load $2, "text"   ; $2 = text
load $0, $9       ; $0 is empty, because $9 was never set
```

## Related

[Free](../Memory/Free.md), [LoadImm](../Memory/LoadImm.md)
