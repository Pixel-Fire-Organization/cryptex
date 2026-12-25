# ModImm

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 22 (`0x16`) |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
modimm $A, X
```

## Description

Stores the remainder of dividing the integer in `$A` by the constant `X`. Stores the result in `$A`.

### Remarks

- `$A = [$A] % X`
- The result takes the sign of the left operand: `-7 % 2` is `-1` and `7 % -2` is `1`.
- Integers are unbounded; see [Values](../../Specs/Values.md).
- There is no float form. Load the constant into a slot and use the `f` instruction.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Left operand and destination, an integer |
| `X` | Constant | Right operand, an integer |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 2 operands | `VM2002` | Built |
| `$A` is MemoryAddress, `X` is Constant | `VM2003` | Built |
| Slot is in range | `VM2007` below 0, `VM2020` above the maximum | Built. Checked for all operands before the instruction runs. |
| Slot is inside the chunk's region | Not assigned | Missing. Regions are planned. |
| `X` is an index into the constants block | `VM2006` | Built (validator and run time) |
| `[$A]` is filled and both values are integers | `VM2011` | Built |
| `X` is not zero | `VM2015` | Built |

## Current implementation

As of `d52e7f4`:

- The validator does not check the value of the constant, so a zero divisor or a float constant is found only at run time.

## Example

```asm
load $0, 50
modimm $0, 8     ; $0 = 2
```

## Related

[Mod](../Math/Mod.md), [DivImm](../Math/DivImm.md)
