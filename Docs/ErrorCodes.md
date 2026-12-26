# Error codes

Codes for errors that happen while a script **runs** are members of the `ErrorCodes` enum. Errors found **before** a script runs have their own list, [below](#validation-codes). How errors behave is described in [Errors](Specs/Errors.md).

## Runtime codes

A script can raise any of these with [`crash`](OpCodes/VM/Crash.md). "Not raised" means that nothing in the VM raises the code itself.

| Code | Name | Message | Kind | Raised when |
|---:|---|---|---|---|
| 0 | `SYS0000_ErrorCodeNotFound` | Error code is not found! Maybe the error code is not included with the other error messages? Code: | - | Not raised. [`geterror`](OpCodes/VM/GetError.md) stores 0 when no error is pending. |
| 1000 | `VM1000_NullEmptyStringForExternalFunction` | Tried to invoke an external function, but provided name that is null or empty! | Fatal | Not raised |
| 2000 | `VM2000_NoChunkFoundToExecute` | Tried to execute a script chunk that doesn't exist! | Fatal | The script has no chunk with the index in `EntryPoint`, in `ExecuteChunk` or in a `call` |
| 2001 | `VM2001_WrongOpCodePassedForScriptOpCode` | Script chunk instruction opcode is not equal to vm instruction! | Fatal | Not raised |
| 2002 | `VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction` | Instruction was supplied with incorrect amount of arguments! | Fatal | Wrong number of operands |
| 2003 | `VM2003_InvalidArgumentTypeSpecifiedForInstruction` | Instruction was supplied with invalid argument! | Fatal | Wrong operand type, or `crash` with an unknown code |
| 2004 | `VM2004_MemoryArgumentIsNotANumber` | Instruction was supplied with memory argument that isn't a memory location! | Fatal | Not raised |
| 2005 | `VM2005_DecimalArgumentIsNotANumber` | Instruction was supplied with decimal argument that isn't a decimal number! | Fatal | Not raised |
| 2006 | `VM2006_ConstantsIndexOutOfRange` | A constant was being fetched with invalid index by an instruction! | Fatal | A constant index is outside the constants block |
| 2007 | `VM2007_InvalidMemoryLocationSpecifiedAsArgument` | Instruction was supplied with an argument that isn't a valid memory location! | Fatal | A negative slot, or `print` on an empty slot |
| 2008 | `VM2008_InvalidInstructionFoundInScriptChunk` | Invalid instruction was found in a script chunk! | Fatal | The opcode is unknown or not built |
| 2009 | `VM2009_ArgumentsWithMismatchedTypesSpecified` | Arguments with mismatched types supplied to an instruction! | Fatal | Not raised. `cmp` on two different kinds raises 2011. |
| 2010 | `VM2010_HexArgumentCannotBeAFloatingPointNumber` | Floating numbers cannot be in hex format! | Fatal | Not raised. Left over from hex constants, which no longer exist. |
| 2011 | `VM2011_InvalidDataTypeAtSpecifiedLocation` | Data at memory location is not valid or not in the specified format! | Fatal | A slot is empty or holds the wrong kind, or a constant has the wrong kind |
| 2012 | `VM2012_InstructionArgumentIsOutOfRange` | An argument of an instruction is out of it's range! | Fatal | A jump leaves the chunk, or the value for `nop`, `crash` or a shift is too large (or negative, for `nop`) |
| 2013 | `VM2013_UnknownInstructionOverloadSpecified` | An unknown instruction overload is specified in an instruction! | Fatal | Not raised |
| 2014 | `VM2014_InvalidInputProvided` | The provided input could not be converted to the expected data type. | Recoverable | Not raised. `read` accepts every character. |
| 2015 | `VM2015_DivisionByZero` | Division by zero attempted. | Fatal | `div`, `divf`, `divimm`, `mod` or `modimm` with a zero divisor |
| 2016 | `VM2016_FloatOverflow` | The result is outside the range of a float. | Fatal | `addf`, `subf`, `mulf`, `divf`, `incf` or `decf` with a result outside the range of `decimal` |
| 2017 | `VM2017_IntegerTooLarge` | The result is too large for an integer. | Fatal | A result above `ExecutorLimits.MaxIntegerSize` |
| 2018 | `VM2018_UnexpectedInternalError` | An unexpected error occurred inside the VM. | Fatal | Any .NET exception that the VM did not expect. It stops the script and does not reach the host. |
| 2019 | `VM2019_NegativeShiftAmount` | An integer cannot be shifted by a negative number of bits. | Fatal | `shl`, `shr`, `shlmem` or `shrmem` with a negative amount |
| 2020 | `VM2020_SlotAboveMaximum` | A slot number is above the highest slot that the host allows. | Fatal | Any instruction with a slot above `ExecutorLimits.HighestSlot` |
| 2021 | `VM2021_IncompatibleScriptVersion` | The script was made for a VM version that this VM cannot run. | Fatal | Running a script that was not validated. See [Versions](VM/Versions.md). |
| 2022 | `VM2022_ScriptNotValidated` | The script has not passed validation, or was changed since. | Fatal | Running a script without a successful `ScriptValidator.Validate` |
| 2024 | `VM2024_MemoryLimitExceeded` | The script needs more memory than the host allows. | Fatal | A value or a page of slots does not fit in `ExecutorLimits.MaxMemory`. A length in `arrcreate` that is too large also gives this. |
| 2025 | `VM2025_InstructionBudgetExceeded` | The script ran more instructions than the host allows. | Fatal | A run executes more than `ExecutorLimits.MaxInstructions` |
| 2026 | `VM2026_ExecutionCancelled` | The host cancelled the script. | Fatal | The host cancels the token that it gave to the run |
| 2027 | `VM2027_CallDepthExceeded` | Chunks call each other more deeply than the host allows. | Fatal | A `call` with `ExecutorLimits.MaxCallDepth` open calls |
| 2028 | `VM2028_TooManyCallArguments` | A call has more arguments than are allowed. | Fatal | An `arg` after `ExecutorLimits.MaxCallArguments` others |
| 2029 | `VM2029_ReturnWithoutCall` | A chunk that was not called has nobody to give a result to. | Fatal | `res` in the chunk where the run started |
| 2030 | `VM2030_ArrayIndexOutOfRange` | The index is outside the array. | Fatal | `arraccess` or `arrset` with a wrong index |
| 2031 | `VM2031_StringPositionOutOfRange` | The position is outside the string. | Recoverable | `strchar` or `strsub` with a wrong position |
| 2032 | `VM2032_TextIsNotANumber` | The text is not a number. | Recoverable | `strnum` with other text |
| 2033 | `VM2033_UnknownHook` | The hook is not declared by the script or not offered by the host. | Fatal | `exec` with a hook that the script does not declare. The validator finds this first. |
| 2034 | `VM2034_HookSignatureMismatch` | The hook has other arguments or another result. | Fatal | `exec` with a wrong number or kind of arguments, or a hook that returns the wrong kind |
| 2035 | `VM2035_HookFailed` | The hook threw an exception. | Fatal | An exception inside a hook. It is in `LastError.Cause`. |
| 2036 | `VM2036_WaitLimitExceeded` | The script waits longer than the host allows. | Fatal | A `nop` that would bring all waits of the run above `ExecutorLimits.MaxWaitTime` |
| 2037 | `VM2037_NoInputAvailable` | There is no more input, or the host did not enable it. | Recoverable | `read` or `readline` at the end of the input, or without a console |
| 2038 | `VM2038_MissingReturn` | The chunk ended without a return. | Fatal | The last instruction of a chunk is not `ret`. The validator finds this first. |
| 2039 | `VM2039_HooksNotAttached` | The script declares hooks, but none are attached to the executor. | Fatal | A run without a successful `Attach` |
| 2040 | `VM2040_IntegerOutsideFloatRange` | The integer is too large for a float. | Recoverable | `itof` with an integer outside the range of a float |
| 2041 | `VM2041_NumberOutsideTypeRange` | The number is outside the range of its type. | Fatal | Compiled code, when a number does not fit into a type of the source language, such as `int` in C# |
| 2042 | `VM2042_ListChangedInLoop` | The list was changed inside of a loop over it. | Fatal | Compiled code, for languages that forbid it, such as C# |
| 2043 | `VM2043_LoopStepIsZero` | The step of a loop is 0. | Fatal | Compiled code, for a counting loop that would never end, such as `for` in Lua |

A **fatal** error stops the script. A **recoverable** one sets the `Error` flag, and the script can ask for it. `ErrorCodesExtensions.IsRecoverable` tells them apart. An instruction cannot report a fatal code through the flag. See [Errors](Specs/Errors.md).

Rules:

- A code never changes its meaning and is never reused, because scripts can compare the number that `geterror` stores.
- Each cause has its own code. New codes get the next free number.
- Every code has a message in `ErrorCodesExtensions.ToMessage`. `crash` treats a number without one as unknown.

## Validation codes

The [validator](Specs/Validation.md) reports members of `ScriptValidationErrorCode`. These have names, not numbers that scripts can see.

| Code | Reported when |
|---|---|
| `InvalidVersion` | The script's VM version is below 1 |
| `InvalidEntryPoint` | No chunk has the index in `EntryPoint`, or the name that was given for it |
| `UnsupportedOpCode` | The opcode is not built, or is newer than the script's version |
| `InvalidOpCode` | The opcode byte is not in the `OpCodes` enum |
| `ArgumentCountMismatch` | Too few or too many operands |
| `InvalidArgumentType` | The operand type is not allowed at that position |
| `ConstantsIndexOutOfRange` | The constant index is outside the constants block |
| `CouldNotLoad` | The file does not exist, or its data could not be read as a script. The message says why. |
| `MissingData` | A chunk, instruction list, operand list or operand is null |
| `SlotOutOfRange` | A slot number is negative or above the highest slot |
| `InvalidJumpTarget` | A jump leads out of its chunk |
| `InvalidConstantKind` | The constant has a kind that the opcode cannot use |
| `InvalidConstantValue` | The constant has a value that the opcode always refuses, such as a zero divisor, or an integer constant is larger than the host allows |
| `MissingComparison` | A conditional jump does not directly follow a `cmp` or `strcmp`, or another jump leads to it |
| `DuplicateChunkName` | A second chunk has the same name |
| `TermNotAllowed` | The script contains `term` |
| `IncompatibleVersion` | The script was made for another major or a newer minor version |
| `DebugNotAllowed` | The file is a debug script, and `ScriptLoadOptions.AllowDebugScripts` is not set |
| `InvalidSignature` | A release script is not signed, or a signature fits none of the host's public keys |
| `FileTooLarge` | The file has more bytes than `ExecutorLimits.MaxFileSize` |

`ScriptValidationWarningCode` has no members at present.
