# Implementation gaps

Where the code at `d52e7f4` differs from the design, or has a problem the design does not mention. Found while these specs were written, by reading the code and running small scripts against it.

[Design](Design.md) lists the defects **A1 to A4** (appendix A) and the large planned changes (appendix B). They are not repeated here. The entries below are **G1 to G17**.

When an entry is fixed, delete it here and remove the note from the page that links to it.

## Summary

| # | Gap | Effect |
|---|---|---|
| G1 | `read` parses a line, not a character | Differs from the design |
| G2 | `OverflowException` escapes the executor | A script can crash the host |
| G3 | `ExecuteChunk` handles errors differently from `ExecuteScript` | A script can crash the host |
| G4 | The entry point is ignored | The wrong chunk runs |
| G5 | `exit` cannot be undone on an executor | Later runs do nothing |
| G6 | The host cannot read the error code | Only text |
| G7 | Null operands make the validator throw | A file can crash the host |
| G8 | Duplicate chunk names are accepted | A chunk never runs |
| G9 | Public methods throw an internal exception type | Hosts cannot catch it by type |
| G10 | Unknown opcode bytes are reported as unsupported | Misleading message |
| G11 | Each executed instruction creates new objects | Slower than needed |
| G12 | Constants of unknown kind are accepted | Damaged files load |
| G13 | Extra bytes after the script are ignored | Damaged files load |
| G14 | The hook types do not fit the design | To be replaced |
| G15 | Rough edges in the JavaScript tool | Confusing messages |
| G16 | Release files cannot be used | Wrong name, no exports |
| G17 | Leftovers of removed features | Misleading for contributors |

G2, G3, G4 and G7 look the most urgent. G2, G3 and G7 let a script or file crash a host that does not catch the exception. G4 runs the wrong code without a sign.

## Running

### G1: `read` parses a line

**Design:** `read` reads one character as an integer. **Code:** `ReadInstruction` calls `Console.ReadLine` and parses the line as an integer. The input `42` stores 42. The design has to say first whether the integer is the character's code or its digit value.

### G2: `OverflowException` escapes the executor

`ExecuteScript` catches only the VM's own exceptions. These throw `System.OverflowException` into the host:

- `addf`, `subf`, `mulf`, `divf`, `incf`, `decf` with a result outside the range of `decimal`, for example the largest value plus itself.
- `shl` by a very large amount, for example 2^31 - 1.

**Fix:** check in the instructions and assign an error code. As a second line of defence, the executor should turn any unexpected exception into a script error.

### G3: `ExecuteChunk` differs from `ExecuteScript`

| | `ExecuteScript` | `ExecuteChunk` |
|---|---|---|
| `term` | Returns `false`, exit code -2 | `TerminateInstructionFoundException` escapes |
| Runtime error | Returns `false`, exit code -1 | Returns `false`, exit code unchanged |

### G4: the entry point is ignored

`ExecuteScript` always runs the chunk `main`. A valid script with the entry point `start`:

- fails with error 2000 if it has no chunk `main`,
- runs `main` in place of `start` if it has both.

**Fix:** pass `EntryPointName` in `Executor.ExecuteScript`.

### G5: exit state is never reset

After `exit`, every later `ExecuteScript` or `ExecuteChunk` on the same executor returns `true` without running anything. The exit code of a failed run also stays after a later successful `ExecuteChunk`. Either a new run should reset both, or an executor should refuse a second run.

### G6: the host cannot read the error code

The code of a runtime error or `crash` appears only in the text given to `PrintingDelegates.WriteError`. The exit code is always -1. The text does not name the chunk or instruction.

### G11: objects created for every instruction

`OpCodeInfo.Get` creates the instruction object, and an array of operand types where there are operands, each time an instruction runs. That is 56 bytes for `inc`. The project's own rules for contributors forbid allocations in this path. A table built once per executor avoids it.

## Loading and validating

### G7: null operands make the validator throw

MessagePack accepts null where an array or object is expected. A file whose instruction has `Args` null, or a null entry in `Args`, loads, and then `ScriptValidator` throws `NullReferenceException` out of `ScriptLoader.LoadAndValidate`.

### G8: duplicate chunk names

Two chunks with the same name pass validation. The first always wins.

### G10: unknown opcode bytes

The last member of `OpCodes` has the value 254, and the check for known opcodes compares with it. Bytes 62 to 254 are therefore reported as "not implemented" and only 255 as unknown.

### G12: unknown constant kinds

A constant with an unknown kind, such as 9, becomes `Undefined` without an error.

### G13: extra bytes

Bytes after the MessagePack object are ignored. With a signature over the whole file this is harmless; until then a damaged file can pass.

## Interfaces

### G9: internal exception type in public methods

`VMRuntimeException` is internal. `VMValue.AsInteger`, `AsFloat`, `AsString`, `ConstantsBlock.Get` and `ExecutorMemory.SetSlot` are public and throw it.

### G14: hook types

`ExternalExecutor` drops results, ignores unknown names, and continues after an empty name. `ExternalRegister` is an empty static class, and the design rules out static registration. See [Hooks](Hooks.md).

## Tools

### G15: JavaScript tool

- `for (const x of ...)` is refused with "ForInStatement is not supported".
- `Program.Main` does not catch compile errors or a missing file, so the user sees a stack trace.
- `Program.Main` converts the exit code to a 32-bit number. A `return` with a larger number throws.

### G16: release files

The publish workflow names the native libraries `MyLibrary-<platform>`. They export no functions.

### G17: leftovers

- `ErrorCodes` 2001, 2004, 2005, 2009, 2010 and 2013 are never raised. 2010 is about hex constants, which no longer exist.
- `InvalidDataType` and `RequiredMessageNotFoundException` are never thrown.
- `CompareFlag` has three values that are never set.
- Comments in `InstructionArgumentType` mention a "Jump Block" that does not exist.
- `.github/copilot-instructions.md` and the skill `create-new-instruction` still name the old folder `Cryptex/Docs` and removed types such as `ScriptFileLoader`, `LoadImm` and `BeginExecution`.
