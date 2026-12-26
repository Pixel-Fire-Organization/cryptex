using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.VM.Execution.Scripts.Validation;

public enum ScriptValidationErrorCode
{
    /// <summary>The major part of the script's <c>VMVersion</c> is less than 1 (no such VM version exists).</summary>
    InvalidVersion,


    /// <summary>The declared entry-point chunk does not exist in the script.</summary>
    InvalidEntryPoint,

    /// <summary>An opcode is defined in the enum but has no implementation in this VM version.</summary>
    UnsupportedOpCode,

    /// <summary>An opcode byte value falls outside the known <see cref="OpCodes" /> range.</summary>
    InvalidOpCode,

    /// <summary>An instruction has fewer or more arguments than its opcode requires.</summary>
    ArgumentCountMismatch,

    /// <summary>An argument has a type that the opcode does not accept at that position.</summary>
    InvalidArgumentType,

    /// <summary>A constant-index argument points beyond the end of the script's constants block.</summary>
    ConstantsIndexOutOfRange,

    /// <summary>The raw script data could not be deserialized.</summary>
    CouldNotLoad,

    /// <summary>A part that every script needs, such as a name or a list of arguments, is null.</summary>
    MissingData,

    /// <summary>A slot number is negative or above <see cref="ExecutorLimits.HighestSlot" />.</summary>
    SlotOutOfRange,

    /// <summary>A jump leads to an instruction that does not exist in its chunk.</summary>
    InvalidJumpTarget,

    /// <summary>A constant has a kind that the opcode cannot use.</summary>
    InvalidConstantKind,

    /// <summary>A constant has a value that the opcode always refuses, such as a divisor of zero.</summary>
    InvalidConstantValue,

    /// <summary>A conditional jump can be reached without a comparison directly before it.</summary>
    MissingComparison,

    /// <summary>Two chunks have the same name, so the second could never run.</summary>
    DuplicateChunkName,

    /// <summary>The script contains <c>term</c>, which only marks corrupt data and is never written by authors.</summary>
    TermNotAllowed,

    /// <summary>The file is larger than <see cref="ExecutorLimits.MaxFileSize" />.</summary>
    FileTooLarge,

    /// <summary>The script was made for another major version of the VM, or for a newer minor version.</summary>
    IncompatibleVersion,

    /// <summary>The file is a debug script, and the host accepts only release scripts.</summary>
    DebugNotAllowed,

    /// <summary>A release script is not signed, or a signature fits none of the host's keys.</summary>
    InvalidSignature,

    /// <summary>The last instruction of a chunk is not <c>ret</c>.</summary>
    MissingReturn,

    /// <summary>A <c>call</c> names a chunk that does not exist.</summary>
    InvalidCallTarget,

    /// <summary>An <c>exec</c> names a hook that the script does not declare.</summary>
    UndeclaredHook,

    /// <summary>The script declares two hooks with the same name.</summary>
    DuplicateHook,
}

