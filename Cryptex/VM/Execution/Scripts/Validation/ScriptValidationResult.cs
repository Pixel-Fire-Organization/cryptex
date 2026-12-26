namespace Cryptex.VM.Execution.Scripts.Validation;

/// <summary>
///     The outcome of a <see cref="ScriptValidator.Validate" /> call.
///     <see cref="IsValid" /> is <c>true</c> when <see cref="Errors" /> is empty.
///     A result may be valid yet still carry <see cref="Warnings" /> (e.g. compatibility mode active).
/// </summary>
public readonly struct ScriptValidationResult
{
    internal ScriptValidationResult(ScriptValidationError[] errors, ScriptValidationWarning[] warnings)
    {
        Errors = errors;
        Warnings = warnings;
    }

    public bool IsValid => Errors is null or { Length: 0 };
    public bool HasWarnings => Warnings is { Length: > 0 };

    public ScriptValidationError[] Errors { get; }
    public ScriptValidationWarning[] Warnings { get; }

    public static ScriptValidationResult Valid { get; } = new([], []);

    /// <summary>The result for data that could not be read, so that there was nothing to validate.</summary>
    internal static ScriptValidationResult Failed(ScriptValidationErrorCode code, string message) =>
        new([new ScriptValidationError(code, message)], []);
}
