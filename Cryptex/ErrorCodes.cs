// The number is part of the name, so that it can be found in a log.
// ReSharper disable InconsistentNaming
namespace Cryptex;

/// <summary>
///     Scripts can compare and raise these numbers, so a code never changes its meaning and is never reused.
/// </summary>
public enum ErrorCodes
{
    SYS0000_ErrorCodeNotFound = 0,

    VM1000_NullEmptyStringForExternalFunction = 1000,

    VM2000_NoChunkFoundToExecute = 2000,
    VM2001_WrongOpCodePassedForScriptOpCode,
    VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction,
    VM2003_InvalidArgumentTypeSpecifiedForInstruction,
    VM2004_MemoryArgumentIsNotANumber,
    VM2005_DecimalArgumentIsNotANumber,
    VM2006_ConstantsIndexOutOfRange,
    VM2007_InvalidMemoryLocationSpecifiedAsArgument,
    VM2008_InvalidInstructionFoundInScriptChunk,
    VM2009_ArgumentsWithMismatchedTypesSpecified,
    VM2010_HexArgumentCannotBeAFloatingPointNumber,
    VM2011_InvalidDataTypeAtSpecifiedLocation,
    VM2012_InstructionArgumentIsOutOfRange,
    VM2013_UnknownInstructionOverloadSpecified,
    VM2014_InvalidInputProvided,
    VM2015_DivisionByZero,
    VM2016_FloatOverflow,
    VM2017_IntegerTooLarge,
    VM2018_UnexpectedInternalError,
    VM2019_NegativeShiftAmount,
    VM2020_SlotAboveMaximum,
    VM2021_IncompatibleScriptVersion,
    VM2022_ScriptNotValidated,

    // 2023 was planned for regions, which are not needed since each call has its own slots.
    VM2024_MemoryLimitExceeded = 2024,
    VM2025_InstructionBudgetExceeded,
    VM2026_ExecutionCancelled,
    VM2027_CallDepthExceeded,
    VM2028_TooManyCallArguments,
    VM2029_ReturnWithoutCall,
    VM2030_ArrayIndexOutOfRange,
    VM2031_StringPositionOutOfRange,
    VM2032_TextIsNotANumber,
    VM2033_UnknownHook,
    VM2034_HookSignatureMismatch,
    VM2035_HookFailed,
    VM2036_WaitLimitExceeded,
    VM2037_NoInputAvailable,
    VM2038_MissingReturn,
    VM2039_HooksNotAttached,
    VM2040_IntegerOutsideFloatRange,
    VM2041_NumberOutsideTypeRange,
    VM2042_ListChangedInLoop,
    VM2043_LoopStepIsZero,
}

public static class ErrorCodesExtensions
{
    /// <summary>
    ///     Whether an instruction reports the error through the <c>Error</c> flag, so that the script can react. All
    ///     other errors stop the script. Broken limits must be among those.
    /// </summary>
    public static bool IsRecoverable(this ErrorCodes code) => code
        is ErrorCodes.VM2014_InvalidInputProvided
        or ErrorCodes.VM2031_StringPositionOutOfRange
        or ErrorCodes.VM2032_TextIsNotANumber
        or ErrorCodes.VM2037_NoInputAvailable
        or ErrorCodes.VM2040_IntegerOutsideFloatRange;

    public static string ToMessage(this ErrorCodes code)
    {
        switch (code)
        {
            case ErrorCodes.SYS0000_ErrorCodeNotFound:
                return "Error code is not found! Maybe the error code is not included with the other error messages? Code: ";

            case ErrorCodes.VM1000_NullEmptyStringForExternalFunction:
                return "Tried to invoke an external function, but provided name that is null or empty!";

            case ErrorCodes.VM2000_NoChunkFoundToExecute:
                return "Tried to execute a script chunk that doesn't exist!";
            case ErrorCodes.VM2001_WrongOpCodePassedForScriptOpCode:
                return "Script chunk instruction opcode is not equal to vm instruction!";
            case ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction:
                return "Instruction was supplied with incorrect amount of arguments!";
            case ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction:
                return "Instruction was supplied with invalid argument!";
            case ErrorCodes.VM2004_MemoryArgumentIsNotANumber:
                return "Instruction was supplied with memory argument that isn't a memory location!";
            case ErrorCodes.VM2005_DecimalArgumentIsNotANumber:
                return "Instruction was supplied with decimal argument that isn't a decimal number!";
            case ErrorCodes.VM2006_ConstantsIndexOutOfRange:
                return "A constant was being fetched with invalid index by an instruction!";
            case ErrorCodes.VM2007_InvalidMemoryLocationSpecifiedAsArgument:
                return "Instruction was supplied with an argument that isn't a valid memory location!";
            case ErrorCodes.VM2008_InvalidInstructionFoundInScriptChunk:
                return "Invalid instruction was found in a script chunk!";
            case ErrorCodes.VM2009_ArgumentsWithMismatchedTypesSpecified:
                return "Arguments with mismatched types supplied to an instruction!";
            case ErrorCodes.VM2010_HexArgumentCannotBeAFloatingPointNumber:
                return "Floating numbers cannot be in hex format!";
            case ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation:
                return "Data at memory location is not valid or not in the specified format!";
            case ErrorCodes.VM2012_InstructionArgumentIsOutOfRange:
                return "An argument of an instruction is out of it's range!";
            case ErrorCodes.VM2013_UnknownInstructionOverloadSpecified:
                return "An unknown instruction overload is specified in an instruction!";
            case ErrorCodes.VM2014_InvalidInputProvided:
                return "The provided input could not be converted to the expected data type.";
            case ErrorCodes.VM2015_DivisionByZero:
                return "Division by zero attempted.";
            case ErrorCodes.VM2016_FloatOverflow:
                return "The result is outside the range of a float.";
            case ErrorCodes.VM2017_IntegerTooLarge:
                return "The result is too large for an integer.";
            case ErrorCodes.VM2018_UnexpectedInternalError:
                return "An unexpected error occurred inside the VM.";
            case ErrorCodes.VM2019_NegativeShiftAmount:
                return "An integer cannot be shifted by a negative number of bits.";
            case ErrorCodes.VM2020_SlotAboveMaximum:
                return "A slot number is above the highest slot that the host allows.";
            case ErrorCodes.VM2021_IncompatibleScriptVersion:
                return "The script was made for a VM version that this VM cannot run.";
            case ErrorCodes.VM2022_ScriptNotValidated:
                return "The script has not passed validation, or was changed since.";
            case ErrorCodes.VM2024_MemoryLimitExceeded:
                return "The script needs more memory than the host allows.";
            case ErrorCodes.VM2025_InstructionBudgetExceeded:
                return "The script ran more instructions than the host allows.";
            case ErrorCodes.VM2026_ExecutionCancelled:
                return "The host cancelled the script.";
            case ErrorCodes.VM2027_CallDepthExceeded:
                return "Chunks call each other more deeply than the host allows.";
            case ErrorCodes.VM2028_TooManyCallArguments:
                return "A call has more arguments than are allowed.";
            case ErrorCodes.VM2029_ReturnWithoutCall:
                return "A chunk that was not called has nobody to give a result to.";
            case ErrorCodes.VM2030_ArrayIndexOutOfRange:
                return "The index is outside the array.";
            case ErrorCodes.VM2031_StringPositionOutOfRange:
                return "The position is outside the string.";
            case ErrorCodes.VM2032_TextIsNotANumber:
                return "The text is not a number.";
            case ErrorCodes.VM2033_UnknownHook:
                return "The hook is not declared by the script or not offered by the host.";
            case ErrorCodes.VM2034_HookSignatureMismatch:
                return "The hook has other arguments or another result.";
            case ErrorCodes.VM2035_HookFailed:
                return "The hook threw an exception.";
            case ErrorCodes.VM2036_WaitLimitExceeded:
                return "The script waits longer than the host allows.";
            case ErrorCodes.VM2037_NoInputAvailable:
                return "There is no more input, or the host did not enable it.";
            case ErrorCodes.VM2038_MissingReturn:
                return "The chunk ended without a return.";
            case ErrorCodes.VM2039_HooksNotAttached:
                return "The script declares hooks, but none are attached to the executor.";
            case ErrorCodes.VM2040_IntegerOutsideFloatRange:
                return "The integer is too large for a float.";
            case ErrorCodes.VM2041_NumberOutsideTypeRange:
                return "The number is outside the range of its type.";
            case ErrorCodes.VM2042_ListChangedInLoop:
                return "The list was changed inside of a loop over it.";
            case ErrorCodes.VM2043_LoopStepIsZero:
                return "The step of a loop is 0.";
        }

        return string.Empty;
    }
}
