# Validation

The validator checks a script without running it. Design section 9.1.

Validation answers one question: is this script well formed? It cannot know what a slot will hold after branches, input or hook results. That is why every instruction also [checks its own inputs](Execution.md) when it runs, even in a validated script.

## Behaviour [Built]

- `ScriptValidator.Validate(script)` returns a `ScriptValidationResult`. It does not change the script.
- It collects **all** problems and does not stop at the first.
- For one instruction it stops at the first failed step of the table below, because later steps depend on earlier ones. Wrong operands are all reported.

| Result member | Meaning |
|---|---|
| `IsValid` | There are no errors |
| `Errors` | Each with `Code`, `Message`, `ChunkName` and `InstructionIndex`. The last two are empty and -1 for problems of the whole script. |
| `HasWarnings`, `Warnings` | Findings that do not prevent running |

## Checks

| # | Check | Code | Status |
|---:|---|---|---|
| 0 | No name, chunk, instruction list, operand list or operand is null | `MissingData` | [Built] |
| 1 | VM version is at least 1 | `InvalidVersion` | [Built], to be replaced by the major and minor rule |
| 2 | The entry point exists | `InvalidEntryPoint` | [Built] |
| 3 | The opcode is known | `InvalidOpCode` | [Built] |
| 4 | The opcode is built in this VM | `UnsupportedOpCode` | [Built] |
| 5 | The opcode is not newer than the script's version | `UnsupportedOpCode` | [Built] |
| 6 | The number of operands | `ArgumentCountMismatch` | [Built] |
| 7 | The type of each operand | `InvalidArgumentType` | [Built], wrong for `shl` and `shr` |
| 8 | Constant indexes | `ConstantsIndexOutOfRange` | [Built] |
| 9 | Jump targets are inside the chunk | - | [Proposed] |
| 10 | Slot numbers are not negative and not above the maximum | - | [Proposed] |
| 11 | Constants have the kind the instruction needs | - | [Proposed] |
| 12 | A conditional jump has its `cmp` | - | [Proposed] |
| 13 | Hooks used by `exec` are declared, and declarations match | - | [Proposed] |

Checks 9 and 11 can be complete: everything they need is in the script. Check 10 needs to know the VM's maximum slot.

### Notes for check 12

The rule in the design is that a jump follows `cmp`. "The instruction before a conditional jump is a `cmp`" is easy to check, but one more condition is needed [Suggested]: no other jump may lead directly to the conditional jump, because it would arrive without a comparison.

## The opcode table

Checks 4 to 7 read `OpCodeInfo`, the table that the executor uses too. Each entry has the version that introduced the opcode, the smallest number of operands, the allowed types per position and the implementation. The largest number of operands is the number of positions.

The table and the instruction class both state which operands are allowed. They must agree. Defect A3 in [Design](Design.md) is a case where they do not: the table expects a slot as the amount for `shl` and `shr`, the instruction a constant. [Suggested]: a test that compares the two for every opcode, which would catch this.

## Current implementation

As of `d52e7f4`:

- Negative slots, jumps out of the chunk, and constants of the wrong kind pass (A2 in [Design](Design.md)).
- Bytes 62 to 254 count as known but not built, so they give `UnsupportedOpCode`. Only 255 gives `InvalidOpCode`, because the last enum member is 254 ([G10](ImplementationGaps.md)).
- Two chunks with the same name pass ([G8](ImplementationGaps.md)).
- A script for a newer VM is valid with a warning. See [Compatibility Mode](../VM/Compatibility%20Mode.md).
- The executor does not ask whether a script was validated.
