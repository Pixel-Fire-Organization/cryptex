# Reg

| | |
|---|---|
| Status | [Planned] |
| Opcode | 44 (`0x2C`), reserved in the `OpCodes` enum |
| Category | [Memory](../OpCodes.md) |

## Signature

```asm
reg $A, $B
```

## Description

Limits the current chunk to the slots from `[$A]` to `[$B]`.

### Remarks

- The bounds are the **values** in `$A` and `$B`, not the slot numbers `$A` and `$B` themselves.
- After `reg`, every read or write outside the region is an error.
- A region protects the caller's data from a called chunk. See [Memory](../../Specs/Memory.md).
- [`unreg`](UnReg.md) removes the region.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Holds the low bound, an integer |
| `$B` | MemoryAddress | Holds the high bound, an integer |

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- Both bounds are integers and valid slot numbers
- The low bound is below the high bound
- The region lies inside the caller's region

## Example

```asm
load $0, 100
load $1, 199
reg $0, $1       ; only $100 to $199 can be used now
```

## Open questions

- Is the high bound part of the region?
- May a chunk replace its region by running `reg` again?

## Related

[UnReg](../Memory/UnReg.md)
