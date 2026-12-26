# Random

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 60 (`0x3C`) |
| Category | [Integrated functions](../OpCodes.md) |

## Signature

```asm
random $A
```

## Description

Stores a random integer in `$A`.

### Remarks

- Not suitable for passwords, keys or anything else that must be hard to guess.
- For a smaller range, follow it with [`modimm`](../Math/ModImm.md).

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the integer |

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

- The value is from 0 to 2^63 - 2 (`Random.Shared.NextInt64()`). The design does not fix a range.
- There is no seed, so runs cannot be repeated exactly.

## Example

```asm
random $1
modimm $1, 6
inc $1           ; a die roll, 1 to 6
```

## Open questions

- Should the range be part of the contract?

## Related

[RandomF](../IntegratedFunctions/RandomF.md), [ModImm](../Math/ModImm.md)
