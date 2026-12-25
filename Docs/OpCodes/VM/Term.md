# Term

| | |
|---|---|
| Status | [Built], since VM version 1 |
| Opcode | 0 (`0x00`) |
| Category | [VM control](../OpCodes.md) |

## Signature

```asm
term
```

## Description

Stops the VM. It is a fail-safe for corrupt data and is never written by authors.

### Remarks

- Opcode 0 is `term` on purpose: memory or a file filled with zero bytes decodes to it and stops.
- A script can never recover from `term`.

## Checks

Made in this order each time the instruction runs. A failed check stops the script unless noted. See [Execution](../../Specs/Execution.md) and [error codes](../../ErrorCodes.md).

| Check | Error | State |
|---|---|---|
| No operands | `ArgumentCountMismatch` from the validator | Built in the validator. The instruction itself stops whatever its operands are. |

## Current implementation

As of `d52e7f4`:

- `ExecuteScript` catches it, writes an error, sets the exit code to -2 and returns `false`.
- `ExecuteChunk` does **not** catch it, so `TerminateInstructionFoundException` escapes into the host ([G3](../../Specs/ImplementationGaps.md)).
- The validator accepts a script that contains `term`.

## Example

```asm
term
```

## Open questions

- Should the validator reject or warn about `term`, since authors must never write it?

## Related

[Exit](../VM/Exit.md), [Crash](../VM/Crash.md)
