# GetError

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 4 (`0x04`) |
| Category | [VM control](../OpCodes.md) |

## Signature

```asm
geterror $A
```

## Description

Stores the pending error code in `$A` and clears the `Error` flag.

### Remarks

- Stores 0 when no error is pending.
- This is the only way for a script to recover from an error.
- Only recoverable errors can be read this way. A fatal error has already stopped the script.

## Operands

| Operand | Type | Meaning |
|---|---|---|
| `$A` | MemoryAddress | Receives the error code as an integer |

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| Exactly 1 operand | `VM2002` | Built |
| `$A` is MemoryAddress | `VM2003` | Built |
| Slot is in range and inside the chunk's region | `VM2007` for a negative slot | Partly built. No upper bound, no region. |

## Flags

Reads and clears `Error`. See [VM Flags](../../VM/VM%20Flags.md).

## Current implementation

As of `d52e7f4`:

- Only [`read`](../IntegratedFunctions/Read.md) sets the flag today, always with code 2014.

## Example

```asm
read $0
geterror $1      ; 0 if the input was valid, 2014 if it was not
```

## Related

[Read](../IntegratedFunctions/Read.md), [Crash](../VM/Crash.md)
