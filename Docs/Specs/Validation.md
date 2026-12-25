# Validation

The validator checks a script without running it. Design section 9.1.

Validation answers one question: is this script well formed? It cannot know what a slot will hold after branches, input or hook results. That is why every instruction also [checks its own inputs](Execution.md) when it runs, even in a validated script.

## Behaviour [Built]

- `ScriptValidator.Validate(script, limits)` returns a `ScriptValidationResult`. It does not change the script.
- It collects **all** problems and does not stop at the first.
- For one instruction it stops at the first failed step of the table below, because later steps depend on earlier ones. Wrong operands are all reported.

| Result member | Meaning |
|---|---|
| `IsValid` | There are no errors |
| `Errors` | Each with `Code`, `Message`, `ChunkIndex`, `ChunkName` and `InstructionIndex`. For problems of the whole script the numbers are -1. The name is also empty in release scripts. |
| `HasWarnings`, `Warnings` | Findings that do not prevent running |

## Checks

| # | Check | Code | Status |
|---:|---|---|---|
| 0 | No chunk, instruction list, operand list or operand is null | `MissingData` | [Built] |
| 1 | The major version is at least 1, and this VM can run the version | `InvalidVersion`, `IncompatibleVersion` | [Built]. Nothing else is checked after this error. |
| 2 | The entry point exists | `InvalidEntryPoint` | [Built] |
| 3 | The opcode is known | `InvalidOpCode` | [Built] |
| 4 | The opcode is built in this VM | `UnsupportedOpCode` | [Built] |
| 5 | The opcode is not newer than the script's version | `UnsupportedOpCode` | [Built] |
| 6 | The number of operands | `ArgumentCountMismatch` | [Built] |
| 7 | The type of each operand | `InvalidArgumentType` | [Built] |
| 8 | Constant indexes | `ConstantsIndexOutOfRange` | [Built] |
| 9 | Jump targets are inside the chunk | `InvalidJumpTarget` | [Built] |
| 10 | Slot numbers are not negative and not above the maximum | `SlotOutOfRange` | [Built] |
| 11 | Constants have the kind the instruction needs, and a value that it can use | `InvalidConstantKind`, `InvalidConstantValue` | [Built] |
| 12 | A conditional jump has its `cmp` | `MissingComparison` | [Built] |
| 13 | Hooks used by `exec` are declared, and no name is declared twice | `UndeclaredHook`, `DuplicateHook` | [Built] |
| 14 | Chunk names, if there are any, are unique | `DuplicateChunkName` | [Built] |
| 15 | The script does not contain `term` | `TermNotAllowed` | [Built] |
| 16 | Integer constants are within `ExecutorLimits.MaxIntegerSize` | `InvalidConstantValue` | [Built] |
| 17 | The last instruction of each chunk is `ret` | `MissingReturn` | [Built] |
| 18 | A `call` names a chunk that exists | `InvalidCallTarget` | [Built] |

Checks 9, 11, 17 and 18 can be complete: everything they need is in the script. Check 10 needs the highest slot that the host allows, so `Validate` takes the same `ExecutorLimits` as the executor.

### Notes for check 12

The rule in the design is that a jump follows a comparison. The instruction directly before a conditional jump must be a `cmp` or `strcmp`, and no other jump may lead to the conditional jump, because it would arrive without a comparison.

### Notes for check 11

Values that an instruction always refuses are found here: a zero divisor for `divimm` and `modimm`, a negative or too large amount for `shl`, `shr` and `nop`, and an unknown code for `crash`.

## The opcode table

Checks 4 to 7 read `OpCodeInfo`, the table that the executor uses too. It is created once and shared. Each entry has the version that introduced the opcode, the smallest number of operands, the allowed types per position and the implementation. The largest number of operands is the number of positions.

The table and the instruction class both state which operands are allowed. They must agree. `OpCodeTableTest` compares the two for every built opcode except `term`, which the validator always refuses.

## Current implementation

As of `d52e7f4`:

- The executor runs only scripts for which `Validate` found no errors. See [Execution](Execution.md).
