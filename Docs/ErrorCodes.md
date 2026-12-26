# Error codes

Codes for errors that happen while a script **runs** are members of the `ErrorCodes` enum. Errors found **before** a script runs have their own list, [below](#validation-codes). How errors behave is described in [Errors](Specs/Errors.md).

## Runtime codes

A script can raise any of these with [`crash`](OpCodes/VM/Crash.md). "Not raised" means that nothing in the VM raises the code itself.

| Code | Name | Message | Raised when |
|---:|---|---|---|
| 0 | `SYS0000_ErrorCodeNotFound` | Error code is not found! Maybe the error code is not included with the other error messages? Code: | Not raised. [`geterror`](OpCodes/VM/GetError.md) stores 0 when no error is pending. |
| 1000 | `VM1000_NullEmptyStringForExternalFunction` | Tried to invoke an external function, but provided name that is null or empty! | Not raised. `ExternalExecutor.Invoke` writes the text "VM1000: " instead. |
| 2000 | `VM2000_NoChunkFoundToExecute` | Tried to execute a script chunk that doesn't exist! | The script has no chunk with the index in `EntryPoint` |
| 2001 | `VM2001_WrongOpCodePassedForScriptOpCode` | Script chunk instruction opcode is not equal to vm instruction! | Not raised |
| 2002 | `VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction` | Instruction was supplied with incorrect amount of arguments! | Wrong number of operands |
| 2003 | `VM2003_InvalidArgumentTypeSpecifiedForInstruction` | Instruction was supplied with invalid argument! | Wrong operand type, or `crash` with an unknown code |
| 2004 | `VM2004_MemoryArgumentIsNotANumber` | Instruction was supplied with memory argument that isn't a memory location! | Not raised |
| 2005 | `VM2005_DecimalArgumentIsNotANumber` | Instruction was supplied with decimal argument that isn't a decimal number! | Not raised |
| 2006 | `VM2006_ConstantsIndexOutOfRange` | A constant was being fetched with invalid index by an instruction! | A constant index is outside the constants block |
| 2007 | `VM2007_InvalidMemoryLocationSpecifiedAsArgument` | Instruction was supplied with an argument that isn't a valid memory location! | A negative slot, or `free` or `print` on an empty slot |
| 2008 | `VM2008_InvalidInstructionFoundInScriptChunk` | Invalid instruction was found in a script chunk! | The opcode is unknown or not built |
| 2009 | `VM2009_ArgumentsWithMismatchedTypesSpecified` | Arguments with mismatched types supplied to an instruction! | Not raised. `cmp` on two different kinds raises 2011. |
| 2010 | `VM2010_HexArgumentCannotBeAFloatingPointNumber` | Floating numbers cannot be in hex format! | Not raised. Left over from hex constants, which no longer exist. |
| 2011 | `VM2011_InvalidDataTypeAtSpecifiedLocation` | Data at memory location is not valid or not in the specified format! | A slot is empty or holds the wrong kind, or a constant has the wrong kind |
| 2012 | `VM2012_InstructionArgumentIsOutOfRange` | An argument of an instruction is out of it's range! | A jump leaves the chunk, or the value for `nop`, `crash` or a shift is too large (or negative, for `nop`) |
| 2013 | `VM2013_UnknownInstructionOverloadSpecified` | An unknown instruction overload is specified in an instruction! | Not raised |
| 2014 | `VM2014_InvalidInputProvided` | The provided input could not be converted to the expected data type. | `read` gets invalid input. The only **recoverable** error: it sets the `Error` flag and the script continues. |
| 2015 | `VM2015_DivisionByZero` | Division by zero attempted. | `div`, `divf`, `divimm`, `mod` or `modimm` with a zero divisor |
| 2016 | `VM2016_FloatOverflow` | The result is outside the range of a float. | `addf`, `subf`, `mulf`, `divf`, `incf` or `decf` with a result outside the range of `decimal` |
| 2017 | `VM2017_IntegerTooLarge` | The result is too large for an integer. | `shl`, `shlmem`, `mul` or `mulimm` with a result that .NET cannot represent |
| 2018 | `VM2018_UnexpectedInternalError` | An unexpected error occurred inside the VM. | Any .NET exception that the VM did not expect. It stops the script and does not reach the host. |
| 2019 | `VM2019_NegativeShiftAmount` | An integer cannot be shifted by a negative number of bits. | `shl`, `shr`, `shlmem` or `shrmem` with a negative amount |
| 2020 | `VM2020_SlotAboveMaximum` | A slot number is above the highest slot that the host allows. | Any instruction with a slot above `ExecutorLimits.HighestSlot` |
| 2021 | `VM2021_IncompatibleScriptVersion` | The script was made for a VM version that this VM cannot run. | Running a script that was not validated. See [Versions](VM/Versions.md). |
| 2022 | `VM2022_ScriptNotValidated` | The script has not passed validation, or was changed since. | Running a script without a successful `ScriptValidator.Validate` |

Two rules would keep codes stable [Suggested]:

- A code never changes its meaning and is never reused, because scripts can compare the number that `geterror` stores.
- Every code gets a message in `ErrorCodesExtensions.ToMessage`. Today `crash` treats a code without a message as unknown.

### Codes the design still needs

The [design](Specs/Design.md) asks for checks that have no code yet: slot outside the region, memory limit, integer size limit, instruction budget, cancellation, call depth, too many arguments, `ret` without `call`, array or string index, unknown hook, hook signature, and an exception inside a hook. Their names and numbers are an open question.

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
| `InvalidConstantValue` | The constant has a value that the opcode always refuses, such as a zero divisor |
| `MissingComparison` | A conditional jump does not directly follow a `cmp`, or another jump leads to it |
| `DuplicateChunkName` | A second chunk has the same name |
| `TermNotAllowed` | The script contains `term` |
| `IncompatibleVersion` | The script was made for another major or a newer minor version |
| `DebugNotAllowed` | The file is a debug script, and `ScriptLoadOptions.AllowDebugScripts` is not set |
| `InvalidSignature` | A release script is not signed, or a signature fits none of the host's public keys |
| `FileTooLarge` | The file has more bytes than `ExecutorLimits.MaxFileSize` |

`ScriptValidationWarningCode` has no members at present.
