using Cryptex.VM.Execution.Instructions;
using Cryptex.VM.Execution.OperationCodes;

// A file or code without nullable checks can put null where the annotations do not allow it.
// ReSharper disable ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
// ReSharper disable NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
namespace Cryptex.VM.Execution.Scripts.Validation;

/// <summary>
///     Validates a <see cref="Script" /> without executing it.
///     Checks for missing parts, VM-version compatibility, entry-point presence, and per-instruction
///     opcode support, arguments, constants, jumps and comparisons.
///     All errors are collected; validation does not stop at the first finding.
///     Non-fatal conditions (e.g. compatibility mode) are reported as <see cref="ScriptValidationWarning" />
///     and do not cause <see cref="ScriptValidationResult.IsValid" /> to return <c>false</c>.
/// </summary>
public static class ScriptValidator
{
    /// <param name="script">The script to check. It is not changed.</param>
    /// <param name="limits">The limits of the executor that will run the script.</param>
    public static ScriptValidationResult Validate(Script script, ExecutorLimits? limits = null)
    {
        var errors = new List<ScriptValidationError>();
        var warnings = new List<ScriptValidationWarning>();
        ValidateVersion(script, errors, warnings);
        ValidateNames(script, errors);
        if (ValidateChunks(script, errors))
        {
            ValidateEntryPoint(script, errors);
            ValidateInstructions(script, limits ?? ExecutorLimits.Default, errors);
        }

        return errors.Count == 0 && warnings.Count == 0
            ? ScriptValidationResult.Valid
            : new ScriptValidationResult(errors.ToArray(), warnings.ToArray());
    }

    private static void ValidateVersion(Script script, List<ScriptValidationError> errors,
        List<ScriptValidationWarning> warnings)
    {
        if (script.VMVersion < 1)
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.InvalidVersion,
                $"Script has an invalid VM version ({script.VMVersion}). Minimum supported version is 1."));
        }
        else if (script.VMVersion > Executor.VM_VERSION)
        {
            warnings.Add(new ScriptValidationWarning(
                ScriptValidationWarningCode.CompatibilityModeActive,
                $"Script targets VM version {script.VMVersion}, but the current VM version is {Executor.VM_VERSION}. " +
                $"The VM will execute in compatibility mode. Behaviour may not be identical to VM version {script.VMVersion}."));
        }
    }

    // The annotations say that nothing in a script is null, but MessagePack accepts null for every array, object
    // and string of a file, and code built without nullable checks can pass it too.
    private static void ValidateNames(Script script, List<ScriptValidationError> errors)
    {
        if (script.ScriptName is null)
            errors.Add(MissingData("The script has no name."));

        if (script.EntryPointName is null)
            errors.Add(MissingData("The script has no entry point name."));
    }

    /// <returns><c>false</c> when a chunk itself is missing, so that nothing can be looked up in the script.</returns>
    private static bool ValidateChunks(Script script, List<ScriptValidationError> errors)
    {
        if (script.Chunks is null)
        {
            errors.Add(MissingData("The script has no list of chunks."));
            return false;
        }

        var complete = true;
        var names = new HashSet<string>();
        for (var i = 0; i < script.Chunks.Length; i++)
        {
            var chunk = script.Chunks[i];
            if (chunk is null)
            {
                errors.Add(MissingData($"Chunk {i} is null."));
                complete = false;
                continue;
            }

            if (chunk.ChunkName is null)
                errors.Add(MissingData($"Chunk {i} has no name."));
            else if (!names.Add(chunk.ChunkName))
                errors.Add(new ScriptValidationError(ScriptValidationErrorCode.DuplicateChunkName,
                    $"Chunk {i} is the second one with the name '{chunk.ChunkName}', so it could never run.",
                    chunk.ChunkName));

            if (chunk.Instructions is null)
                errors.Add(MissingData($"Chunk {i} has no list of instructions.", chunk.ChunkName));
        }

        return complete;
    }

    private static ScriptValidationError MissingData(string message, string? chunkName = null, int index = -1)
        => new(ScriptValidationErrorCode.MissingData, message, chunkName ?? "", index);

    private static void ValidateEntryPoint(Script script, List<ScriptValidationError> errors)
    {
        if (script.EntryPointName is not null && script.GetChunk(script.EntryPointName) is null)
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.InvalidEntryPoint,
                $"Entry point chunk '{script.EntryPointName}' does not exist in the script."));
        }
    }

    private static void ValidateInstructions(Script script, ExecutorLimits limits, List<ScriptValidationError> errors)
    {
        var opCodes = OpCodeInfo.GetTable(script.VMVersion);
        foreach (var chunk in script.Chunks)
        {
            if (chunk.Instructions is null)
                continue;

            for (var i = 0; i < chunk.Instructions.Length; i++)
                ValidateInstruction(chunk.Instructions[i], i, chunk.ChunkName ?? "", script, opCodes, limits, errors);

            ValidateJumps(chunk, errors);
        }
    }

    private static void ValidateInstruction(ScriptInstruction instruction, int index,
        string chunkName, Script script, OpCodeInfo[] opCodes, ExecutorLimits limits, List<ScriptValidationError> errors)
    {
        if (!OpCodeInfo.IsKnownOpCode(instruction.Code))
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.InvalidOpCode,
                $"Unknown opcode 0x{(byte)instruction.Code:X2} at instruction {index} in chunk '{chunkName}'.",
                chunkName, index));
            return;
        }

        if (instruction.Code == OpCodes.Term)
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.TermNotAllowed,
                $"'Term' at instruction {index} in chunk '{chunkName}' marks corrupt data and cannot be part of a script.",
                chunkName, index));
            return;
        }

        var info = opCodes[(byte)instruction.Code];
        if (!info.IsSupported)
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.UnsupportedOpCode,
                $"Opcode '{instruction.Code}' at instruction {index} in chunk '{chunkName}' is not implemented in this VM.",
                chunkName, index));
            return;
        }

        if (info.IntroducedInVersion > script.VMVersion)
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.UnsupportedOpCode,
                $"Opcode '{instruction.Code}' at instruction {index} in chunk '{chunkName}' was introduced in VM version {info.IntroducedInVersion}, but script targets version {script.VMVersion}.",
                chunkName, index));
            return;
        }

        if (instruction.Args is null)
        {
            errors.Add(MissingData(
                $"Opcode '{instruction.Code}' at instruction {index} in chunk '{chunkName}' has no list of arguments.",
                chunkName, index));
            return;
        }

        if (instruction.Args.Length < info.MinArgCount || instruction.Args.Length > info.MaxArgCount)
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.ArgumentCountMismatch,
                $"Opcode '{instruction.Code}' at instruction {index} in chunk '{chunkName}' expects {info.MinArgCount}-{info.MaxArgCount} argument(s) but received {instruction.Args.Length}.",
                chunkName, index));
            return;
        }

        for (var j = 0; j < instruction.Args.Length; j++)
        {
            var arg = instruction.Args[j];
            if (arg is null)
            {
                errors.Add(MissingData(
                    $"Argument {j} of '{instruction.Code}' at instruction {index} in chunk '{chunkName}' is null.",
                    chunkName, index));
                continue;
            }

            var allowed = info.ArgAllowedTypes[j];
            var argTypeFlag = ToAllowedArgTypes(arg.Type);
            if ((allowed & argTypeFlag) == 0)
            {
                errors.Add(new ScriptValidationError(
                    ScriptValidationErrorCode.InvalidArgumentType,
                    $"Argument {j} of '{instruction.Code}' at instruction {index} in chunk '{chunkName}' has invalid type '{arg.Type}'.",
                    chunkName, index));
                continue;
            }

            if (arg.Type is InstructionArgumentType.MemoryAddress && (uint)arg.Value > (uint)limits.HighestSlot)
            {
                errors.Add(new ScriptValidationError(
                    ScriptValidationErrorCode.SlotOutOfRange,
                    $"Argument {j} of '{instruction.Code}' at instruction {index} in chunk '{chunkName}' names slot {arg.Value}, but slots go from 0 to {limits.HighestSlot}.",
                    chunkName, index));
            }

            if (arg.Type is InstructionArgumentType.Constant)
                ValidateConstant(instruction.Code, arg.Value, j, index, chunkName, script.ConstantsBlock, errors);
        }
    }

    private static void ValidateConstant(OpCodes code, int constantIndex, int argument, int index, string chunkName,
        ConstantsBlock constants, List<ScriptValidationError> errors)
    {
        if ((uint)constantIndex >= (uint)constants.Count)
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.ConstantsIndexOutOfRange,
                $"Argument {argument} of '{code}' at instruction {index} in chunk '{chunkName}' references constant index {constantIndex}, but the constants block has {constants.Count} entr{(constants.Count == 1 ? "y" : "ies")}.",
                chunkName, index));
            return;
        }

        if (!ConstantRules.NeedsInteger(code))
            return;

        var value = constants.Get(constantIndex);
        if (!value.IsInteger)
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.InvalidConstantKind,
                $"'{code}' at instruction {index} in chunk '{chunkName}' needs an integer constant, but constant {constantIndex} is of kind {value.Kind}.",
                chunkName, index));
        }
        else if (ConstantRules.FindProblem(code, value.AsInteger()) is { } problem)
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.InvalidConstantValue,
                $"'{code}' at instruction {index} in chunk '{chunkName}' cannot use constant {constantIndex}: {problem}.",
                chunkName, index));
        }
    }

    private static void ValidateJumps(ScriptChunk chunk, List<ScriptValidationError> errors)
    {
        var instructions = chunk.Instructions;
        var chunkName = chunk.ChunkName ?? "";
        var targets = new HashSet<int>();

        for (var i = 0; i < instructions.Length; i++)
        {
            foreach (var arg in instructions[i].Args ?? [])
            {
                if (arg is not { Type: InstructionArgumentType.Label })
                    continue;

                targets.Add(arg.Value);
                if ((uint)arg.Value >= (uint)instructions.Length)
                    errors.Add(new ScriptValidationError(
                        ScriptValidationErrorCode.InvalidJumpTarget,
                        $"'{instructions[i].Code}' at instruction {i} in chunk '{chunkName}' leads to instruction {arg.Value}, but the chunk has {instructions.Length}.",
                        chunkName, i));
            }
        }

        for (var i = 0; i < instructions.Length; i++)
        {
            if (!instructions[i].Code.IsConditionalJump())
                continue;

            if (i == 0 || instructions[i - 1].Code != OpCodes.Cmp)
                errors.Add(new ScriptValidationError(
                    ScriptValidationErrorCode.MissingComparison,
                    $"'{instructions[i].Code}' at instruction {i} in chunk '{chunkName}' does not directly follow a 'Cmp'.",
                    chunkName, i));
            else if (targets.Contains(i))
                errors.Add(new ScriptValidationError(
                    ScriptValidationErrorCode.MissingComparison,
                    $"'{instructions[i].Code}' at instruction {i} in chunk '{chunkName}' is the target of a jump, which skips its 'Cmp'.",
                    chunkName, i));
        }
    }

    private static AllowedArgTypes ToAllowedArgTypes(InstructionArgumentType type) => type switch
    {
        InstructionArgumentType.Constant => AllowedArgTypes.Constant,
        InstructionArgumentType.MemoryAddress => AllowedArgTypes.MemoryAddress,
        InstructionArgumentType.Label => AllowedArgTypes.Label,
        _ => AllowedArgTypes.None,
    };
}