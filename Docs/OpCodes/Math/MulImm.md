# MulImm

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 20 (`0x14`) |
| Category | [Math](../OpCodes.md) |

## Signature

```asm
mulimm $A, X
```

## Description

Multiplies the integer in `$A` by the constant `X`. Stores the result in `$A`.

### Remarks

- `$A = [$A] * X`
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
| Result fits in a .NET `BigInteger` | `VM2017` | Built |
| Result size is within the integer limit | Not assigned | Missing. Integers grow until the host runs out of memory. |

## Current implementation

As of `d52e7f4`:

- The validator does not check the kind of the constant, so a float constant is found only at run time.

## Example

```asm
load $0, 5
mulimm $0, 10    ; $0 = 50
```

## Related

[Mul](../Math/Mul.md)
