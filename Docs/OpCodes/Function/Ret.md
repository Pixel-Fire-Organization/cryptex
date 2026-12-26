# Ret

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 26 (`0x1A`) |
| Category | [Functions](../OpCodes.md) |

## Signature

```asm
ret
```

## Description

Ends the current chunk and returns to the chunk that called it.

### Remarks

- Clears the slots of the chunk, so nothing leaks between calls.
- The value set by [`res`](Res.md) goes to the slot named by the `call`. Without `res` that slot is emptied.
- In the chunk where the run started it ends the script with exit code 0. The slots stay readable for the host.
- **Every chunk needs a `ret` as its last instruction.** The validator reports `MissingReturn` otherwise.
- See [Functions](../../Specs/Functions.md) for all rules.

## Checks

Made in this order each time the instruction runs. A failed check stops the script. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| No operands | `VM2002` | Built |
| A chunk does not run past its last instruction | `VM2038` | Built. Possible only if the script was changed after the validation. |

## Example

```asm
res $0
ret
```

## Related

[Call](../Function/Call.md), [Res](../Function/Res.md)
