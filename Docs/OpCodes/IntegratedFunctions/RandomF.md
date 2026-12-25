# RandomF

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 61 (`0x3D`) |
| Category | [Integrated functions](../OpCodes.md) |

## Signature

```asm
randomf $A
```

## Description

Stores a random float from 0.0 to 1.0 in `$A`.

### Remarks

- Not suitable for passwords, keys or anything else that must be hard to guess.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the float |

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

- Converts `Random.Shared.NextDouble()` to `decimal`, which keeps about 15 digits. 1.0 itself is possible, but only through that rounding.

## Example

```asm
randomf $1
```

## Related

[Random](../IntegratedFunctions/Random.md)
