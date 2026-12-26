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
/// </summary>
public static class ScriptValidator
{
    /// <param name="script">
    ///     The script to check. The executor accepts it if there are no errors, until it is changed.
    /// </param>
    /// <param name="limits">The limits of the executor that will run the script.</param>
    public static ScriptValidationResult Validate(Script script, ExecutorLimits? limits = null)
    {
        var result = FindErrors(script, limits ?? ExecutorLimits.Default);
        script.IsValidated = result.IsValid;
        return result;
    }

    private static ScriptValidationResult FindErrors(Script script, ExecutorLimits limits)
    {
        // Opcodes may mean something else in another version, so nothing further can be said about the script.
        if (CheckVersion(script.VMVersion) is { } versionError)
            return new ScriptValidationResult([versionError], []);

        var errors = new List<ScriptValidationError>();
        if (ValidateChunks(script, errors))
        {
            ValidateEntryPoint(script, errors);
            ValidateInstructions(script, limits, errors);
        }

        ValidateConstants(script.ConstantsBlock, limits, errors);
        ValidateHooks(script, errors);

        return errors.Count == 0
            ? ScriptValidationResult.Valid
            : new ScriptValidationResult(errors.ToArray(), []);
    }

    internal static ScriptValidationError? CheckVersion(VMVersion version)
    {
        if (version.Major < 0 || version is { Major: 0, Minor: 0 })
            return new ScriptValidationError(ScriptValidationErrorCode.InvalidVersion,
                $"Script has an invalid VM version ({version}). The first version is 0.1.");

        return Executor.VM_VERSION.CanRun(version)
            ? null
            : new ScriptValidationError(ScriptValidationErrorCode.IncompatibleVersion,
                $"The script was made for VM version {version}, but this VM has version {Executor.VM_VERSION}. It runs only scripts with the same major and an equal or older minor version.");
    }

    // The annotations say that nothing in a script is null except names, but MessagePack accepts null for every array
    // and object of a file, and code built without nullable checks can pass it too.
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

            var position = new ChunkPosition(i, chunk.ChunkName);
            if (chunk.ChunkName is not null && !names.Add(chunk.ChunkName))
                errors.Add(new ScriptValidationError(ScriptValidationErrorCode.DuplicateChunkName,
                    $"Chunk {i} is the second one with the name {position}, so it cannot be found by its name.", position));

            if (chunk.Instructions is null)
                errors.Add(MissingData($"Chunk {position} has no list of instructions.", position));
        }

        return complete;
    }

    private static ScriptValidationError MissingData(string message, ChunkPosition? chunk = null, int index = -1)
        => new(ScriptValidationErrorCode.MissingData, message, chunk, index);

    private static void ValidateEntryPoint(Script script, List<ScriptValidationError> errors)
    {
        if (!script.HasChunk(script.EntryPoint))
            errors.Add(new ScriptValidationError(ScriptValidationErrorCode.InvalidEntryPoint,
                script.EntryPoint < 0
                    ? "The script has no entry point, or no chunk has its name."
                    : $"The entry point is chunk {script.EntryPoint}, but the script has {script.Chunks.Length}."));
    }

    private static void ValidateInstructions(Script script, ExecutorLimits limits, List<ScriptValidationError> errors)
    {
        for (var i = 0; i < script.Chunks.Length; i++)
        {
            var chunk = script.Chunks[i];
            if (chunk.Instructions is null)
                continue;

            var position = new ChunkPosition(i, chunk.ChunkName);
            for (var j = 0; j < chunk.Instructions.Length; j++)
                ValidateInstruction(chunk.Instructions[j], j, position, script, limits, errors);

            ValidateJumps(chunk.Instructions, position, errors);
            ValidateCalls(chunk.Instructions, position, script, errors);

            if (chunk.Instructions.LastOrDefault().Code != OpCodes.Ret)
                errors.Add(new ScriptValidationError(ScriptValidationErrorCode.MissingReturn,
                    $"Chunk {position} does not end with 'Ret'. Every chunk needs one as its last instruction.",
                    position, chunk.Instructions.Length - 1));
        }
    }

    private static void ValidateInstruction(ScriptInstruction instruction, int index,
        ChunkPosition chunk, Script script, ExecutorLimits limits, List<ScriptValidationError> errors)
    {
        if (!OpCodeInfo.IsKnownOpCode(instruction.Code))
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.InvalidOpCode,
                $"Unknown opcode 0x{(byte)instruction.Code:X2} at instruction {index} in chunk {chunk}.",
                chunk, index));
            return;
        }

        if (instruction.Code == OpCodes.Term)
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.TermNotAllowed,
                $"'Term' at instruction {index} in chunk {chunk} marks corrupt data and cannot be part of a script.",
                chunk, index));
            return;
        }

        var info = OpCodeInfo.Table[(byte)instruction.Code];
        if (!info.IsSupported)
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.UnsupportedOpCode,
                $"Opcode '{instruction.Code}' at instruction {index} in chunk {chunk} is not implemented in this VM.",
                chunk, index));
            return;
        }

        var introduced = info.IntroducedInVersion;
        if ((introduced.Major, introduced.Minor).CompareTo((script.VMVersion.Major, script.VMVersion.Minor)) > 0)
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.UnsupportedOpCode,
                $"Opcode '{instruction.Code}' at instruction {index} in chunk {chunk} was introduced in VM version {info.IntroducedInVersion}, but script targets version {script.VMVersion}.",
                chunk, index));
            return;
        }

        if (instruction.Args is null)
        {
            errors.Add(MissingData(
                $"Opcode '{instruction.Code}' at instruction {index} in chunk {chunk} has no list of arguments.",
                chunk, index));
            return;
        }

        if (instruction.Args.Length < info.MinArgCount || instruction.Args.Length > info.MaxArgCount)
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.ArgumentCountMismatch,
                $"Opcode '{instruction.Code}' at instruction {index} in chunk {chunk} expects {info.MinArgCount}-{info.MaxArgCount} argument(s) but received {instruction.Args.Length}.",
                chunk, index));
            return;
        }

        for (var j = 0; j < instruction.Args.Length; j++)
        {
            var arg = instruction.Args[j];
            if (arg is null)
            {
                errors.Add(MissingData(
                    $"Argument {j} of '{instruction.Code}' at instruction {index} in chunk {chunk} is null.",
                    chunk, index));
                continue;
            }

            var allowed = info.ArgAllowedTypes[j];
            var argTypeFlag = ToAllowedArgTypes(arg.Type);
            if ((allowed & argTypeFlag) == 0)
            {
                errors.Add(new ScriptValidationError(
                    ScriptValidationErrorCode.InvalidArgumentType,
                    $"Argument {j} of '{instruction.Code}' at instruction {index} in chunk {chunk} has invalid type '{arg.Type}'.",
                    chunk, index));
                continue;
            }

            if (arg.Type is InstructionArgumentType.MemoryAddress && (uint)arg.Value > (uint)limits.HighestSlot)
            {
                errors.Add(new ScriptValidationError(
                    ScriptValidationErrorCode.SlotOutOfRange,
                    $"Argument {j} of '{instruction.Code}' at instruction {index} in chunk {chunk} names slot {arg.Value}, but slots go from 0 to {limits.HighestSlot}.",
                    chunk, index));
            }

            if (arg.Type is InstructionArgumentType.External && (uint)arg.Value >= (uint)script.Hooks.Count)
            {
                errors.Add(new ScriptValidationError(
                    ScriptValidationErrorCode.UndeclaredHook,
                    $"'{instruction.Code}' at instruction {index} in chunk {chunk} names hook {arg.Value}, but the script declares {script.Hooks.Count}.",
                    chunk, index));
            }

            if (arg.Type is InstructionArgumentType.Constant)
                ValidateConstant(instruction.Code, arg.Value, j, index, chunk, script.ConstantsBlock, errors);
        }
    }

    private static void ValidateConstants(ConstantsBlock constants, ExecutorLimits limits, List<ScriptValidationError> errors)
    {
        for (var i = 0; i < constants.Count; i++)
            if (constants.Get(i).LargeIntegerBytes is var size && size > limits.MaxIntegerSize)
                errors.Add(new ScriptValidationError(ScriptValidationErrorCode.InvalidConstantValue,
                    $"Constant {i} is an integer of {size} bytes, but at most {limits.MaxIntegerSize} are allowed."));
            else if (constants.Get(i).IsArray)
                errors.Add(new ScriptValidationError(ScriptValidationErrorCode.InvalidConstantKind,
                    $"Constant {i} is an array. Scripts have to create their arrays."));
    }

    private static void ValidateHooks(Script script, List<ScriptValidationError> errors)
    {
        var names = new HashSet<string>();
        for (var i = 0; i < script.Hooks.Count; i++)
            if (script.Hooks[i] is not { } hook)
                errors.Add(MissingData($"The declaration of hook {i} is null."));
            else if (!names.Add(hook.Name))
                errors.Add(new ScriptValidationError(ScriptValidationErrorCode.DuplicateHook,
                    $"The hook {hook.Name} is declared twice."));
    }

    private static void ValidateConstant(OpCodes code, int constantIndex, int argument, int index, ChunkPosition chunk,
        ConstantsBlock constants, List<ScriptValidationError> errors)
    {
        if ((uint)constantIndex >= (uint)constants.Count)
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.ConstantsIndexOutOfRange,
                $"Argument {argument} of '{code}' at instruction {index} in chunk {chunk} references constant index {constantIndex}, but the constants block has {constants.Count} entr{(constants.Count == 1 ? "y" : "ies")}.",
                chunk, index));
            return;
        }

        if (!ConstantRules.NeedsInteger(code))
            return;

        var value = constants.Get(constantIndex);
        if (!value.IsInteger)
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.InvalidConstantKind,
                $"'{code}' at instruction {index} in chunk {chunk} needs an integer constant, but constant {constantIndex} is of kind {value.Kind}.",
                chunk, index));
        }
        else if (ConstantRules.FindProblem(code, value.AsInteger()) is { } problem)
        {
            errors.Add(new ScriptValidationError(
                ScriptValidationErrorCode.InvalidConstantValue,
                $"'{code}' at instruction {index} in chunk {chunk} cannot use constant {constantIndex}: {problem}.",
                chunk, index));
        }
    }

    private static void ValidateJumps(ScriptInstruction[] instructions, ChunkPosition chunk, List<ScriptValidationError> errors)
    {
        var targets = new HashSet<int>();

        for (var i = 0; i < instructions.Length; i++)
        {
            if (instructions[i].Code == OpCodes.Call)
                continue; // Its label is a chunk.

            foreach (var arg in instructions[i].Args ?? [])
            {
                if (arg is not { Type: InstructionArgumentType.Label })
                    continue;

                targets.Add(arg.Value);
                if ((uint)arg.Value >= (uint)instructions.Length)
                    errors.Add(new ScriptValidationError(
                        ScriptValidationErrorCode.InvalidJumpTarget,
                        $"'{instructions[i].Code}' at instruction {i} in chunk {chunk} leads to instruction {arg.Value}, but the chunk has {instructions.Length}.",
                        chunk, i));
            }
        }

        for (var i = 0; i < instructions.Length; i++)
        {
            if (!instructions[i].Code.IsConditionalJump())
                continue;

            if (i == 0 || !instructions[i - 1].Code.IsComparison())
                errors.Add(new ScriptValidationError(
                    ScriptValidationErrorCode.MissingComparison,
                    $"'{instructions[i].Code}' at instruction {i} in chunk {chunk} does not directly follow a 'Cmp' or 'StrCmp'.",
                    chunk, i));
            else if (targets.Contains(i))
                errors.Add(new ScriptValidationError(
                    ScriptValidationErrorCode.MissingComparison,
                    $"'{instructions[i].Code}' at instruction {i} in chunk {chunk} is the target of a jump, which skips its comparison.",
                    chunk, i));
        }
    }

    private static void ValidateCalls(ScriptInstruction[] instructions, ChunkPosition chunk, Script script,
        List<ScriptValidationError> errors)
    {
        for (var i = 0; i < instructions.Length; i++)
        {
            if (instructions[i].Code != OpCodes.Call)
                continue;

            foreach (var arg in instructions[i].Args ?? [])
                if (arg is { Type: InstructionArgumentType.Label } && !script.HasChunk(arg.Value))
                    errors.Add(new ScriptValidationError(
                        ScriptValidationErrorCode.InvalidCallTarget,
                        $"'{OpCodes.Call}' at instruction {i} in chunk {chunk} names chunk {arg.Value}, but the script has {script.Chunks.Length}.",
                        chunk, i));
        }
    }

    private static AllowedArgTypes ToAllowedArgTypes(InstructionArgumentType type) => type switch
    {
        InstructionArgumentType.Constant => AllowedArgTypes.Constant,
        InstructionArgumentType.MemoryAddress => AllowedArgTypes.MemoryAddress,
        InstructionArgumentType.Label => AllowedArgTypes.Label,
        InstructionArgumentType.External => AllowedArgTypes.External,
        _ => AllowedArgTypes.None,
    };
}