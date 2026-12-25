# UnReg

| | |
|---|---|
| Status | [Planned] |
| Opcode | 45 (`0x2D`), reserved in the `OpCodes` enum |
| Category | [Memory](../OpCodes.md) |

## Signature

```asm
unreg
```

## Description

Removes the region that the current chunk set with [`reg`](Reg.md).

### Remarks

- If the chunk set no region, nothing happens.
- A chunk cannot remove a region that its caller set.

## Checks

Required by the design. No error codes are assigned yet. The [common checks](../../Specs/Execution.md) on operand count and types also apply.

- Only a region this chunk set is removed

## Example

```asm
unreg
```

## Related

[Reg](../Memory/Reg.md)
